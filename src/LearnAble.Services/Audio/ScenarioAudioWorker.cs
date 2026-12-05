using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Audio;

public sealed class ScenarioAudioWorker(IServiceScopeFactory scopes, ITtsClient tts,
    IAudioObjectStorage storage, IOptions<S3AudioSettings> audioSettings, IOptions<TtsSettings> settings,
    TimeProvider time, ILogger<ScenarioAudioWorker> logger) : BackgroundService
{
    public async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        if (!settings.Value.Enabled) { return false; }
        // DbContextOptions retains scoped EF services; keep them alive through completion.
        await using var scope = scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ScenarioAudioWorkerRepository>();
        var job = await repository.ClaimAsync(time.GetUtcNow(), settings.Value.ProcessingLease, ct);
        if (job is null) { return false; }
        string? uploaded = null;
        var bucket = audioSettings.Value.BucketName;
        try
        {
            var result = await tts.SynthesizeAsync(job.Paper.Scenario ?? "", settings.Value.Voice, ct);
            uploaded = $"{audioSettings.Value.KeyPrefix.Trim('/')}/scenarios/{job.ExamPaperId}/{Guid.NewGuid():N}.wav";
            using var data = new MemoryStream(result.Audio, writable: false);
            await storage.UploadAsync(bucket, uploaded, data, result.ContentType, ct);
            var audio = new ExamPaperScenarioAudio
            {
                ExamPaperId = job.ExamPaperId,
                Bucket = bucket,
                ObjectKey = uploaded,
                ContentType = result.ContentType,
                SourceHash = job.SourceHash,
                SizeBytes = result.Audio.LongLength,
                ContentSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(result.Audio)).ToLowerInvariant()
            };
            if (!await repository.CompleteAsync(job.ExamPaperId, job.Revision, audio, null, time.GetUtcNow(), ct))
            {
                await storage.DeleteAsync(bucket, uploaded, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger.LogWarning("Scenario audio generation failed ({ErrorType}).", error.GetType().Name);
            await repository.CompleteAsync(job.ExamPaperId, job.Revision, null, "TTS_OR_STORAGE_FAILED", time.GetUtcNow(), ct,
                settings.Value.MaxAttempts, settings.Value.RetryBaseDelaySeconds, settings.Value.MaxRetryDelaySeconds);
        }
        return true;
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await RunOnceAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogWarning("Scenario audio worker unavailable ({ErrorType}).", error.GetType().Name); }
            await Task.Delay(TimeSpan.FromSeconds(settings.Value.PollIntervalSeconds), ct);
        }
    }
}
