using LearnAble.BE.Services.Settings;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Questions;
using System.Security.Cryptography;
using System.Linq.Expressions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class QuestionAudioService : IQuestionAudioService
{
    private readonly IQuestionRepository _questions;
    private readonly IGenericRepository<QuestionOption> _options;
    private readonly IGenericRepository<QuestionAudio> _questionAudio;
    private readonly IGenericRepository<QuestionOptionAudio> _optionAudio;
    private readonly IAudioObjectStorage _storage;
    private readonly IOptions<S3AudioSettings> _settings;
    private readonly ILogger<QuestionAudioService> _logger;
    private readonly IQuestionAudioGenerationScheduler? _audioGeneration;

    public QuestionAudioService(
        IQuestionRepository questions,
        IGenericRepository<QuestionOption> options,
        IGenericRepository<QuestionAudio> questionAudio,
        IGenericRepository<QuestionOptionAudio> optionAudio,
        IAudioObjectStorage storage,
        IOptions<S3AudioSettings> settings,
        ILogger<QuestionAudioService> logger,
        IQuestionAudioGenerationScheduler? audioGeneration = null
    )
    {
        _questions = questions;
        _options = options;
        _questionAudio = questionAudio;
        _optionAudio = optionAudio;
        _storage = storage;
        _settings = settings;
        _logger = logger;
        _audioGeneration = audioGeneration;
    }

    public async Task<AudioUploadResult> UploadQuestionAsync(Guid questionId, string fileName, Stream data, CancellationToken ct)
    {
        await using var transaction = await _questions.BeginApprovalAsync(ct);
        var parent = await RequireQuestionAsync(questionId);
        return await UploadAsync(
            _questionAudio,
            a => a.QuestionId == questionId && a.Segment == "Question",
            () => new QuestionAudio { QuestionId = questionId },
            $"questions/{questionId}",
            fileName,
            data,
            ct,
            parent,
            null,
            transaction
        );
    }

    public async Task<AudioUploadResult> UploadOptionAsync(Guid optionId, string fileName, Stream data, CancellationToken ct)
    {
        await using var transaction = await _questions.BeginApprovalAsync(ct);
        var option = await RequireOptionAsync(optionId);
        var parent = await RequireQuestionAsync(option.QuestionId);
        if (parent.QuestionType == QuestionType.Essay)
        {
            throw new InvalidRequestException("Essay questions cannot have answer-option audio.");
        }

        return await UploadAsync(
            _optionAudio,
            a => a.OptionId == optionId,
            () => new QuestionOptionAudio { OptionId = optionId },
            $"question-options/{optionId}",
            fileName,
            data,
            ct,
            parent,
            optionId,
            transaction
        );
    }

    public async Task<AudioPlaybackDto> GetQuestionAsync(Guid questionId, CancellationToken ct)
    {
        _ = await _questions.GetWithOptionsAsync(questionId) ?? throw new EntityNotFoundException("Question", questionId);
        return await ReadAsync(_questionAudio, a => a.QuestionId == questionId && a.Segment == "Question", ct);
    }

    public async Task<AudioPlaybackDto> GetOptionAsync(Guid optionId, CancellationToken ct)
    {
        await RequireOptionAsync(optionId);
        return await ReadAsync(_optionAudio, a => a.OptionId == optionId, ct);
    }

    public async Task RemoveQuestionAudioAsync(Guid questionId, CancellationToken ct = default)
    {
        await using var transaction = await _questions.BeginApprovalAsync(ct);
        var parent = await RequireQuestionAsync(questionId);
        await DeleteAsync(_questionAudio, a => a.QuestionId == questionId && a.Segment == "Question", ct, parent, null, transaction);
    }

    public async Task RemoveOptionAudioAsync(Guid optionId, CancellationToken ct = default)
    {
        await using var transaction = await _questions.BeginApprovalAsync(ct);
        var option = await RequireOptionAsync(optionId);
        var parent = await RequireQuestionAsync(option.QuestionId);
        await DeleteAsync(_optionAudio, a => a.OptionId == optionId, ct, parent, optionId, transaction);
    }

    private async Task DeleteAsync<T>(IGenericRepository<T> repository, Expression<Func<T, bool>> predicate, CancellationToken ct, Question parent, Guid? optionId, IRepositoryTransaction? transaction)
        where T : class, IStoredAudio
    {
        var audio = await repository.FindSingleAsync(predicate, ct);
        if (audio is null)
        {
            return;
        }

        // Delete the immutable S3 object first. A storage failure leaves metadata available for retry.
        // S3 DeleteObject also succeeds for an already missing key, allowing recovery after a DB failure.
        // Generated TTS objects are content-addressed and may be shared by other segments: keep them.
        if (!AudioGenerationText.IsSharedTtsObject(_settings.Value.KeyPrefix, audio.ObjectKey))
        {
            await _storage.DeleteAsync(audio.Bucket, audio.ObjectKey, ct);
        }

        QuestionEligibility.InvalidateApproval(parent);
        _questions.UpdateApprovalState(parent);
        repository.Remove(audio);
        if (_audioGeneration is not null)
        {
            await _audioGeneration.RequeueAfterAudioRemovedAsync(parent.QuestionId, optionId, ct);
        }

        try
        {
            await repository.SaveChangesAsync();
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
        }
        catch (RepositoryException)
        {
            throw new AudioConflictException();
        }
    }

    private async Task<Question> RequireQuestionAsync(Guid id)
    {
        return await _questions.GetByIdAsync(id) ?? throw new EntityNotFoundException("Question", id);
    }

    private async Task<QuestionOption> RequireOptionAsync(Guid id)
    {
        return await _options.GetByIdAsync(id) ?? throw new EntityNotFoundException("Question option", id);
    }

    private async Task<AudioUploadResult> UploadAsync<T>(
        IGenericRepository<T> repository,
        Expression<Func<T, bool>> predicate,
        Func<T> create,
        string folder,
        string fileName,
        Stream data,
        CancellationToken ct,
        Question parent,
        Guid? optionId,
        IRepositoryTransaction? transaction
    )
        where T : class, IStoredAudio
    {
        fileName = Path.GetFileName(fileName.Replace('\\', '/'));
        if (fileName.Length > 255)
        {
            throw new InvalidRequestException("The file name must not exceed 255 characters.");
        }

        using var mp3 = await Mp3Upload.ReadAsync(fileName, data, ct);
        var audio = await repository.FindSingleAsync(predicate, ct);
        var created = audio is null;
        var hash = Convert.ToHexString(SHA256.HashData(mp3.GetBuffer().AsSpan(0, (int)mp3.Length))).ToLowerInvariant();
        // Replaying an identical completed request must not upload another object or change metadata.
        if (audio is not null && audio.ContentSha256 == hash && audio.OriginalFileName == fileName && audio.Bucket == _settings.Value.BucketName && await _storage.ExistsAsync(audio.Bucket, audio.ObjectKey, ct))
        {
            // Re-uploading the same recording still confirms it for the current text (for example after a
            // text edit queued TTS), so the segment must leave Pending even though the file is unchanged.
            if (_audioGeneration is not null && await _audioGeneration.MarkManualAudioAsync(parent.QuestionId, optionId, audio.ObjectKey, ct))
            {
                try
                {
                    await repository.SaveChangesAsync();
                }
                catch (RepositoryException)
                {
                    throw new AudioConflictException();
                }
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return new AudioUploadResult(Map(audio), false);
        }

        var previousBucket = audio?.Bucket;
        var previousKey = audio?.ObjectKey;
        var bucket = _settings.Value.BucketName;
        var prefix = _settings.Value.KeyPrefix.Trim('/');
        var key = $"{(prefix.Length == 0 ? "" : prefix + "/")}{folder}/{Guid.NewGuid():N}.mp3";
        await _storage.UploadAsync(bucket, key, mp3, ct);
        try
        {
            if (audio is null)
            {
                audio = create();
                await repository.AddAsync(audio);
            }

            audio.Bucket = bucket;
            audio.ObjectKey = key;
            audio.OriginalFileName = fileName;
            audio.ContentType = "audio/mpeg";
            audio.SizeBytes = mp3.Length;
            audio.ContentSha256 = hash;
            audio.UploadedAt = DateTimeOffset.UtcNow;
            audio.Revision = Guid.NewGuid();
            QuestionEligibility.InvalidateApproval(parent);
            _questions.UpdateApprovalState(parent);
            if (_audioGeneration is not null)
            {
                // Hand-recorded audio wins: TTS must not overwrite it or keep the segment Pending.
                await _audioGeneration.MarkManualAudioAsync(parent.QuestionId, optionId, key, ct);
            }

            await repository.SaveChangesAsync();
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
        }
        catch (RepositoryException)
        {
            await CleanupAsync(bucket, key);
            throw new AudioConflictException();
        }
        catch
        {
            await CleanupAsync(bucket, key);
            throw;
        }

        // Failed best-effort cleanup must not turn a committed upload into a reported failure.
        if (previousBucket is not null && previousKey is not null)
        {
            await CleanupAsync(previousBucket, previousKey);
        }

        return new AudioUploadResult(Map(audio), created);
    }

    private async Task<AudioPlaybackDto> ReadAsync<T>(IGenericRepository<T> repository, Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class, IStoredAudio
    {
        var audio = await repository.FindSingleAsync(predicate, ct) ?? throw new EntityNotFoundException("Audio", Guid.Empty);
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
        var url = await _storage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expiresAt, ct);
        return new AudioPlaybackDto(Map(audio), url, expiresAt);
    }

    private async Task CleanupAsync(string bucket, string key)
    {
        if (AudioGenerationText.IsSharedTtsObject(_settings.Value.KeyPrefix, key))
        {
            return;
        }

        try
        {
            await _storage.DeleteAsync(bucket, key, CancellationToken.None);
        }
        catch (FileStorageException)
        {
            _logger.LogWarning("A superseded or uncommitted S3 audio object needs cleanup: {Bucket}/{Key}", bucket, key);
        }
    }

    private static AudioFileDto Map(IStoredAudio audio)
    {
        return new(audio.AudioId, audio.OriginalFileName, audio.ContentType, audio.SizeBytes, audio.UploadedAt);
    }
}
