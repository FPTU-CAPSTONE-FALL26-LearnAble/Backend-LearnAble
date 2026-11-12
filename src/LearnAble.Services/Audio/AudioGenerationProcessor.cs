using System.Security.Cryptography;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Audio;

public enum AudioGenerationPassResult
{
    /// <summary>No segment is due.</summary>
    Idle,

    /// <summary>At least one due segment was handled; run another pass immediately.</summary>
    Processed,

    /// <summary>TTS or storage is unavailable; wait before the next pass.</summary>
    Unavailable
}

/// <summary>
/// One pass of the TTS pipeline: claim a due segment, synthesize it, upload the WAV and publish it as the
/// segment's current audio. Segments are processed one at a time because the TTS service is sequential.
/// Every database step uses a fresh scope so a long synthesis never holds a stale change tracker.
/// </summary>
public sealed class AudioGenerationProcessor
{
    private const string Mp3ContentType = "audio/mpeg";
    private readonly IAudioTranscoder _transcoder;
    private readonly IServiceScopeFactory _scopes;
    private readonly ITtsClient _tts;
    private readonly IAudioObjectStorage _storage;
    private readonly TtsSettings _settings;
    private readonly S3AudioSettings _audioSettings;
    private readonly TimeProvider _time;
    private readonly ILogger<AudioGenerationProcessor> _logger;

    public AudioGenerationProcessor(
        IServiceScopeFactory scopes,
        ITtsClient tts,
        IAudioObjectStorage storage,
        IOptions<TtsSettings> settings,
        IOptions<S3AudioSettings> audioSettings,
        TimeProvider time,
        ILogger<AudioGenerationProcessor> logger,
        IAudioTranscoder transcoder
    )
    {
        _scopes = scopes;
        _tts = tts;
        _storage = storage;
        _settings = settings.Value;
        _audioSettings = audioSettings.Value;
        _time = time;
        _logger = logger;
        _transcoder = transcoder;
    }

    public async Task<AudioGenerationPassResult> RunOnceAsync(CancellationToken ct)
    {
        List<Guid> due;
        await using (var scope = _scopes.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IAudioGenerationJobRepository>();
            due = await repository.GetDueIdsAsync(_time.GetUtcNow(), _settings.BatchSize, ct);
        }

        if (due.Count == 0)
        {
            return AudioGenerationPassResult.Idle;
        }

        // Do not claim anything while the model is loading or the service is down: segments stay Pending.
        if (!await _tts.IsHealthyAsync(ct))
        {
            _logger.LogInformation("TTS service is not ready; {Count} audio segment(s) stay Pending.", due.Count);
            return AudioGenerationPassResult.Unavailable;
        }

        foreach (var id in due)
        {
            if (!await ProcessAsync(id, ct))
            {
                return AudioGenerationPassResult.Unavailable;
            }
        }

        return AudioGenerationPassResult.Processed;
    }

    /// <summary>Returns false when the pass should stop because TTS or storage is unavailable.</summary>
    private async Task<bool> ProcessAsync(Guid generationId, CancellationToken ct)
    {
        var claim = await ClaimAsync(generationId, ct);
        if (claim is null)
        {
            return true;
        }

        try
        {
            var result = await _tts.SynthesizeAsync(claim.Text, _settings.Voice, ct);
            result = result with { Audio = await _transcoder.WavToMp3Async(result.Audio, ct), ContentType = Mp3ContentType };
            var bucket = _audioSettings.BucketName;
            var key = AudioGenerationText.StorageKey(_audioSettings.KeyPrefix, result.CacheKey);
            if (!await _storage.ExistsAsync(bucket, key, ct))
            {
                using var data = new MemoryStream(result.Audio, false);
                await _storage.UploadAsync(bucket, key, data, Mp3ContentType, ct);
            }

            await CompleteAsync(claim, result, bucket, key, ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Host shutdown: return the segment to the queue without spending an attempt.
            await ReleaseAsync(claim, countAttempt: false, null, TimeSpan.Zero, CancellationToken.None);
            throw;
        }
        catch (TtsException exception) when (exception.Failure is TtsFailure.Unavailable or TtsFailure.Unauthorized)
        {
            if (exception.Failure == TtsFailure.Unauthorized)
            {
                _logger.LogError("TTS rejected the configured API key; audio generation is paused.");
            }

            await ReleaseAsync(claim, countAttempt: false, exception.Message, TimeSpan.FromSeconds(_settings.UnavailableDelaySeconds), ct);
            return false;
        }
        catch (TtsException exception) when (exception.Failure == TtsFailure.InvalidInput)
        {
            await FailAsync(claim, exception.Message, ct);
            return true;
        }
        catch (TtsException exception)
        {
            await ReleaseAsync(claim, countAttempt: true, exception.Message, null, ct);
            return true;
        }
        catch (AudioEncodingException exception)
        {
            await ReleaseAsync(claim, countAttempt: !exception.Unavailable, exception.Message,
                exception.Unavailable ? TimeSpan.FromSeconds(_settings.UnavailableDelaySeconds) : null, ct);
            return !exception.Unavailable;
        }
        catch (FileStorageException)
        {
            await ReleaseAsync(claim, countAttempt: false, "Audio storage is unavailable.", TimeSpan.FromSeconds(_settings.UnavailableDelaySeconds), ct);
            return false;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // Count unexpected failures so one segment cannot loop forever; never expose internal details.
            _logger.LogError("Audio segment {GenerationId} failed unexpectedly ({ErrorType}).", claim.GenerationId, exception.GetType().Name);
            try
            {
                await ReleaseAsync(claim, countAttempt: true, "Unexpected error while generating audio.", null, ct);
            }
            catch (Exception releaseException) when (releaseException is not OperationCanceledException)
            {
                // The lease expires and the segment is reclaimed later.
            }

            return false;
        }
    }

    private async Task<Claim?> ClaimAsync(Guid generationId, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAudioGenerationJobRepository>();
        var item = await repository.GetWorkItemAsync(generationId, ct);
        var now = _time.GetUtcNow();
        if (item is null || !IsDue(item.Generation, now))
        {
            return null;
        }

        var generation = item.Generation;
        var text = AudioGenerationText.Normalize(item.Option?.Content ?? item.Question.Content);
        if (text.Length == 0)
        {
            generation.Status = AudioGenerationStatus.Failed;
            generation.AttemptCount++;
            generation.LastError = "The text is empty.";
            generation.LockedUntil = null;
            generation.UpdatedAt = now;
            generation.Version = Guid.NewGuid();
            await TrySaveAsync(repository, ct);
            return null;
        }

        generation.Status = AudioGenerationStatus.Processing;
        generation.LockedUntil = now + _settings.ProcessingLease;
        generation.UpdatedAt = now;
        generation.Version = Guid.NewGuid();
        if (!await TrySaveAsync(repository, ct))
        {
            // Another worker or a lecturer changed the segment first.
            return null;
        }

        return new Claim(generationId, generation.Version, text, AudioGenerationText.Hash(text));
    }

    private async Task CompleteAsync(Claim claim, TtsSynthesisResult result, string bucket, string key, CancellationToken ct)
    {
        string? previousBucket = null;
        string? previousKey = null;
        await using (var scope = _scopes.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IAudioGenerationJobRepository>();
            var item = await LoadOwnedAsync(repository, claim, ct);
            if (item is null)
            {
                // The text was edited, audio was uploaded by hand or the segment was deleted meanwhile.
                _logger.LogInformation("Discarded stale TTS result for audio segment {GenerationId}.", claim.GenerationId);
                return;
            }

            var now = _time.GetUtcNow();
            IStoredAudio audio;
            if (item.Generation.OptionId.HasValue)
            {
                audio = item.OptionAudio ?? new QuestionOptionAudio { OptionId = item.Generation.OptionId.Value };
                if (item.OptionAudio is null)
                {
                    repository.AddAudio((QuestionOptionAudio)audio);
                }
            }
            else
            {
                audio = item.QuestionAudio ?? new QuestionAudio { QuestionId = item.Question.QuestionId };
                if (item.QuestionAudio is null)
                {
                    repository.AddAudio((QuestionAudio)audio);
                }
            }

            if (audio.ObjectKey != key)
            {
                previousBucket = string.IsNullOrEmpty(audio.Bucket) ? null : audio.Bucket;
                previousKey = string.IsNullOrEmpty(audio.ObjectKey) ? null : audio.ObjectKey;
            }

            audio.Bucket = bucket;
            audio.ObjectKey = key;
            audio.OriginalFileName = $"tts-{result.CacheKey}.mp3";
            audio.ContentType = Mp3ContentType;
            audio.SizeBytes = result.Audio.LongLength;
            audio.ContentSha256 = Convert.ToHexString(SHA256.HashData(result.Audio)).ToLowerInvariant();
            audio.UploadedAt = now;
            audio.Revision = Guid.NewGuid();

            // Same rule as a manual upload: changed audio needs a new approval.
            if (item.Question.Status == QuestionStatus.Active)
            {
                QuestionEligibility.InvalidateApproval(item.Question);
            }

            var generation = item.Generation;
            generation.Status = AudioGenerationStatus.Ready;
            generation.ContentSha256 = claim.TextHash;
            generation.AudioStorageKey = key;
            generation.AudioDurationSeconds = result.DurationSeconds;
            generation.TtsCacheKey = result.CacheKey;
            generation.Voice = result.Voice;
            generation.ModelVersion = result.ModelVersion;
            generation.LastError = null;
            generation.LockedUntil = null;
            generation.UpdatedAt = now;
            generation.Version = Guid.NewGuid();
            if (!await TrySaveAsync(repository, ct))
            {
                _logger.LogInformation("Discarded TTS result for audio segment {GenerationId} after a concurrent change.", claim.GenerationId);
                return;
            }
        }

        // Replaced hand-uploaded objects belong to this segment only; shared TTS objects are never deleted.
        if (previousBucket is not null && previousKey is not null && !AudioGenerationText.IsSharedTtsObject(_audioSettings.KeyPrefix, previousKey))
        {
            try
            {
                await _storage.DeleteAsync(previousBucket, previousKey, CancellationToken.None);
            }
            catch (FileStorageException)
            {
                _logger.LogWarning("A superseded audio object needs cleanup: {Bucket}/{Key}", previousBucket, previousKey);
            }
        }
    }

    private async Task ReleaseAsync(Claim claim, bool countAttempt, string? error, TimeSpan? delay, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAudioGenerationJobRepository>();
        var item = await LoadOwnedAsync(repository, claim, ct);
        if (item is null)
        {
            return;
        }

        var generation = item.Generation;
        var now = _time.GetUtcNow();
        if (countAttempt)
        {
            generation.AttemptCount++;
        }

        generation.LastError = Truncate(error) ?? generation.LastError;
        generation.LockedUntil = null;
        generation.UpdatedAt = now;
        generation.Version = Guid.NewGuid();
        if (countAttempt && generation.AttemptCount >= _settings.MaxAttempts)
        {
            generation.Status = AudioGenerationStatus.Failed;
        }
        else
        {
            generation.Status = AudioGenerationStatus.Pending;
            generation.NextAttemptAt = now + (delay ?? RetryDelay(generation.AttemptCount));
        }

        await TrySaveAsync(repository, ct);
    }

    private async Task FailAsync(Claim claim, string error, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAudioGenerationJobRepository>();
        var item = await LoadOwnedAsync(repository, claim, ct);
        if (item is null)
        {
            return;
        }

        var generation = item.Generation;
        generation.AttemptCount++;
        generation.Status = AudioGenerationStatus.Failed;
        generation.LastError = Truncate(error);
        generation.LockedUntil = null;
        generation.UpdatedAt = _time.GetUtcNow();
        generation.Version = Guid.NewGuid();
        await TrySaveAsync(repository, ct);
    }

    internal TimeSpan RetryDelay(int attempts)
    {
        var exponent = Math.Clamp(attempts - 1, 0, 20);
        var seconds = Math.Min((double)_settings.RetryBaseDelaySeconds * Math.Pow(2, exponent), _settings.MaxRetryDelaySeconds);
        return TimeSpan.FromSeconds(seconds);
    }

    private static async Task<AudioGenerationWorkItem?> LoadOwnedAsync(IAudioGenerationJobRepository repository, Claim claim, CancellationToken ct)
    {
        var item = await repository.GetWorkItemAsync(claim.GenerationId, ct);
        return item is not null && item.Generation.Status == AudioGenerationStatus.Processing && item.Generation.Version == claim.Version ? item : null;
    }

    private static bool IsDue(QuestionAudioGeneration generation, DateTimeOffset now)
    {
        return (generation.Status == AudioGenerationStatus.Pending && generation.NextAttemptAt <= now) ||
            (generation.Status == AudioGenerationStatus.Processing && generation.LockedUntil < now);
    }

    private static async Task<bool> TrySaveAsync(IAudioGenerationJobRepository repository, CancellationToken ct)
    {
        try
        {
            await repository.SaveChangesAsync(ct);
            return true;
        }
        catch (RepositoryException exception) when (exception.Failure is PersistenceFailure.Concurrency or PersistenceFailure.UniqueConstraint or PersistenceFailure.ForeignKey)
        {
            return false;
        }
    }

    private static string? Truncate(string? value)
    {
        return value is null ? null : value.Length <= 500 ? value : value[..500];
    }

    private sealed record Claim(Guid GenerationId, Guid Version, string Text, string TextHash);
}
