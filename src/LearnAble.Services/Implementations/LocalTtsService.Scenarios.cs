using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class LocalTtsService
{
    private IQueryable<ExamPaperScenarioAudioGeneration> OwnedScenarioJobs => repository.ScenarioJobs.Where(j =>
        j.Paper.ExamSubject.CreatedBy == Owner && j.Paper.ExamSubject.Subject.UniversityId == access.UniversityId);

    private Task<bool> IsScenarioJobAsync(Guid id, CancellationToken ct) => OwnedScenarioJobs.AnyAsync(j => j.JobId == id, ct);
    private Task<bool> HasScenarioLeaseAsync(Guid agentId, CancellationToken ct) => OwnedScenarioJobs.AnyAsync(j =>
        j.LocalAgentId == agentId && j.Status == "Processing" && j.LockedUntil > Now, ct);

    private static bool CurrentScenario(ExamPaperScenarioAudioGeneration job) =>
        job.Paper.Status == ExamPaperStatus.Draft && job.Paper.PublishedAt is null && !string.IsNullOrWhiteSpace(job.Paper.Scenario) &&
        job.SourceHash == AudioGenerationText.Hash(job.Paper.Scenario);

    private async Task<ExamPaperScenarioAudioGeneration?> NextScenarioAsync(TtsAgentRegistration device, CancellationToken ct)
    {
        var jobs = await OwnedScenarioJobs.Include(j => j.Paper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject)
            .Where(j => j.Status == "Pending" && j.NextAttemptAt <= Now || j.Status == "Processing" && j.LockedUntil <= Now)
            .OrderBy(j => j.NextAttemptAt).ThenBy(j => j.JobId).Take(1000).ToListAsync(ct);
        foreach (var job in jobs)
        {
            if (!CurrentScenario(job) || job.Attempts >= _settings.MaxAttempts)
            {
                job.Status = !CurrentScenario(job) ? "Cancelled" : "Failed";
                job.ErrorCode = job.Status == "Cancelled" ? "SCENARIO_CHANGED" : "LEASE_EXPIRED";
                job.LocalLeaseHash = null; job.LocalAgentId = null; job.LockedUntil = null;
                job.LocalUploadKey = null; job.Revision = Guid.NewGuid();
                continue;
            }
            TtsQuestionVoiceDto voice;
            try { voice = ScenarioTts.Voice(job, _settings); }
            catch (ExamAuthoringException) { continue; }
            // A queued voice/model is immutable until an explicit retry after failure or content edit.
            if ((job.ModelId is not null && job.ModelId != voice.ModelId) ||
                (job.ModelVersion is not null && job.ModelVersion != voice.ModelVersion) || !ScenarioTts.Supports(device, voice)) { continue; }
            return job;
        }
        await SaveQuestionJobsAsync(ct);
        return null;
    }

    private async Task<TtsClaimDto> ClaimScenarioAsync(TtsAgentRegistration device, ExamPaperScenarioAudioGeneration job, CancellationToken ct)
    {
        var voice = ScenarioTts.Voice(job, _settings);
        var token = Secret();
        job.Status = "Processing"; job.Attempts++; job.LocalAgentId = device.Id; job.LocalLeaseHash = Hash(token);
        job.LocalUploadKey = null; job.LockedUntil = Now.AddSeconds(_settings.LeaseSeconds); job.ErrorCode = null;
        job.VoiceId = voice.VoiceId; job.ModelId = voice.ModelId; job.ModelVersion = voice.ModelVersion; job.Revision = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
        return new(job.JobId, null, token, job.LockedUntil.Value, job.Paper.Scenario!, voice.VoiceId, 1,
            voice.ModelId, voice.ModelVersion, "ExamPaperScenario", Language: voice.Language, PaperId: job.ExamPaperId,
            SourceHash: job.SourceHash, SourceRevision: job.Revision);
    }

    private async Task<ExamPaperScenarioAudioGeneration> LeasedScenarioAsync(Guid agentId, Guid id, string token, CancellationToken ct, bool completed = false)
    {
        await DeviceAsync(agentId, ct);
        var job = await OwnedScenarioJobs.Include(j => j.Paper).ThenInclude(p => p.ExamSubject).ThenInclude(e => e.Subject)
            .SingleOrDefaultAsync(j => j.JobId == id && j.LocalAgentId == agentId, ct)
            ?? throw Error(LocalTtsError.NotFound, "Job not found.");
        ValidateScenarioLease(job, token, completed);
        return job;
    }

    private void ValidateScenarioLease(ExamPaperScenarioAudioGeneration job, string token, bool completed)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128 || job.LocalLeaseHash != Hash(token) || !CurrentScenario(job) ||
            (!(completed && job.Status == "Ready") && (job.Status != "Processing" || job.LockedUntil is null || job.LockedUntil <= Now)))
        { throw Error(LocalTtsError.Conflict, "Scenario job lease is stale, expired or cancelled."); }
    }

    private async Task<TtsLeaseDto> RenewScenarioAsync(Guid agentId, Guid id, string token, CancellationToken ct)
    {
        var job = await LeasedScenarioAsync(agentId, id, token, ct);
        job.LockedUntil = Now.AddSeconds(_settings.LeaseSeconds); job.Revision = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
        return new(job.LockedUntil.Value);
    }

    private async Task<TtsLinkDto> UploadScenarioAsync(Guid agentId, Guid id, string token, CancellationToken ct)
    {
        var job = await LeasedScenarioAsync(agentId, id, token, ct);
        job.LocalUploadKey ??= $"tts-staging/scenarios/{job.ExamPaperId}/{job.JobId}/{Guid.NewGuid():N}.wav";
        var expiry = Now.AddMinutes(2);
        if (expiry > job.LockedUntil) { expiry = job.LockedUntil.Value; }
        var url = await storage.GetUploadUrlAsync(QuestionBucket, job.LocalUploadKey, expiry, ct);
        job.Revision = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
        return new(url, expiry);
    }

    private async Task CompleteScenarioAsync(Guid agentId, Guid id, string token, CancellationToken ct)
    {
        var job = await LeasedScenarioAsync(agentId, id, token, ct, completed: true);
        if (job.Status == "Ready") { return; }
        if (job.LocalUploadKey is null) { throw Error(LocalTtsError.Conflict, "Upload required before completion."); }
        if (job.ModelId == "smoke" || job.ModelVersion?.StartsWith("smoke", StringComparison.OrdinalIgnoreCase) == true)
        { throw Error(LocalTtsError.Conflict, "Smoke audio cannot be published."); }
        var revision = job.Revision;
        var staging = job.LocalUploadKey;
        var bytes = await storage.ReadWaveAsync(QuestionBucket, staging, ct);
        LocalTtsWave.Validate(bytes);
        var key = $"{(audioSettings?.Value ?? new()).KeyPrefix.Trim('/')}/scenarios/{job.ExamPaperId}/local-tts/{Guid.NewGuid():N}.wav";
        var saved = false;
        try
        {
            await storage.SealAsync(QuestionBucket, key, bytes, ct);
            await repository.RefreshScenarioAsync(job, true, ct);
            if (job.Revision != revision || job.LocalAgentId != agentId || job.Paper.ExamSubject.CreatedBy != Owner)
            { throw Error(LocalTtsError.Conflict, "Scenario changed during audio verification."); }
            ValidateScenarioLease(job, token, false);
            var audio = await repository.ScenarioAudio.SingleOrDefaultAsync(a => a.ExamPaperId == job.ExamPaperId, ct);
            if (audio is null) { audio = new ExamPaperScenarioAudio { ExamPaperId = job.ExamPaperId }; repository.Add(audio); }
            audio.Bucket = QuestionBucket; audio.ObjectKey = key; audio.ContentType = "audio/wav"; audio.SizeBytes = bytes.LongLength;
            audio.SourceHash = job.SourceHash; audio.ContentSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
            audio.Revision = Guid.NewGuid();
            job.Status = "Ready"; job.ErrorCode = null; job.LockedUntil = null; job.Revision = Guid.NewGuid();
            await SaveQuestionJobsAsync(ct);
            saved = true;
        }
        finally
        {
            // Never remove existing published objects or let cleanup hide the original failure.
            if (!saved) { await DeleteScenarioObjectAsync(key); }
        }
        await DeleteScenarioObjectAsync(staging);
    }

    private async Task DeleteScenarioObjectAsync(string key)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { await storage.DeleteAsync(QuestionBucket, key, timeout.Token); }
        catch (Exception error) when (error is LearnAble.BE.Repositories.Exceptions.FileStorageException or OperationCanceledException) { /* Best effort; configure a lifecycle policy for tts-staging/. */ }
    }

    private async Task FailScenarioAsync(Guid agentId, Guid id, string token, bool retryable, CancellationToken ct)
    {
        var job = await LeasedScenarioAsync(agentId, id, token, ct);
        var staging = job.LocalUploadKey;
        job.Status = retryable && job.Attempts < _settings.MaxAttempts ? "Pending" : "Failed";
        job.ErrorCode = "AGENT_GENERATION_FAILED"; job.LocalLeaseHash = null; job.LocalAgentId = null;
        job.LockedUntil = null; job.LocalUploadKey = null;
        job.NextAttemptAt = Now.AddSeconds(Math.Min(1800, 30 * Math.Pow(2, Math.Min(job.Attempts - 1, 20))));
        job.Revision = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
        if (staging is not null) { await DeleteScenarioObjectAsync(staging); }
    }
}
