using System.Security.Cryptography;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Questions;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class LocalTtsService
{
    private string QuestionBucket => (audioSettings?.Value ?? new()).BucketName;
    private IQueryable<QuestionAudioGeneration> OwnedQuestionJobs => repository.QuestionJobs
        .Where(g => g.LocalRequestedBy == Owner && g.Question.CreatedBy == Owner);

    public Task<IReadOnlyList<TtsQuestionJobDto>> GenerateQuestionAsync(Guid questionId, TtsQuestionGenerateDto request, CancellationToken ct) =>
        Locked<IReadOnlyList<TtsQuestionJobDto>>(async () =>
        {
            var owner = Lecturer;
            var voice = ResolveQuestionVoice(request);
            var question = await repository.Questions.Include(q => q.Options).Include(q => q.Images)
                .SingleOrDefaultAsync(q => q.QuestionId == questionId && q.CreatedBy == owner, ct)
                ?? throw Error(LocalTtsError.NotFound, "Question not found.");
            if (question.Status == QuestionStatus.Archived)
            { throw Error(LocalTtsError.Conflict, "Archived questions cannot generate audio."); }
            var segments = new List<(Guid? OptionId, string Segment, string Text)> { (null, "Question", QuestionSpokenText.Compose(question)) };
            segments.AddRange(QuestionSpokenText.CodingSegments(question.CodingConfigurationJson).Select(part => ((Guid?)null, part.Segment, part.Text)));
            if (request.IncludeOptions)
            {
                segments.AddRange(question.Options.OrderBy(o => o.DisplayOrder).Select(o => ((Guid?)o.OptionId, "Question", o.Content)));
            }
            foreach (var segment in segments)
            {
                if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(segment.Text) || segment.Text.Length > 100000)
                { throw Error(LocalTtsError.InvalidRequest, "Supply an idempotency UUID and 1–100000 narration characters."); }
            }
            var jobs = await repository.QuestionJobs.Where(g => g.QuestionId == questionId).ToListAsync(ct);
            var questionAudioKeys = await repository.QuestionAudio.Where(a => a.QuestionId == questionId).ToDictionaryAsync(a => a.Segment, a => a.ObjectKey, ct);
            var optionAudioKeys = await repository.OptionAudio.Where(a => a.QuestionOption.QuestionId == questionId)
                .ToDictionaryAsync(a => a.OptionId, a => a.ObjectKey, ct);
            string? ExistingKey(Guid? optionId, string segment) => optionId.HasValue ? optionAudioKeys.GetValueOrDefault(optionId.Value) : questionAudioKeys.GetValueOrDefault(segment);
            // Validate the whole request before changing any tracked row.
            foreach (var segment in segments)
            {
                var job = jobs.SingleOrDefault(g => g.OptionId == segment.OptionId && g.Segment == segment.Segment);
                if (job?.LocalRequestKey == request.IdempotencyKey &&
                    (job.ContentSha256 != AudioGenerationText.Hash(segment.Text) || !SameVoice(job, voice)))
                { throw Error(LocalTtsError.Conflict, "Content or voice changed. Use a new idempotency key."); }
                if (job is not null && !request.Force && job.LocalRequestedBy == owner &&
                    (job.Status is AudioGenerationStatus.Pending or AudioGenerationStatus.Processing ||
                        (job.Status == AudioGenerationStatus.Ready && !string.IsNullOrEmpty(ExistingKey(job.OptionId, job.Segment)))) && !SameVoice(job, voice))
                { throw Error(LocalTtsError.Conflict, "An audio job is already queued with a different voice. Use force to replace it."); }
            }
            bool Reuse(QuestionAudioGeneration job) => job.LocalRequestKey == request.IdempotencyKey ||
                (!request.Force && ((job.Status == AudioGenerationStatus.Ready && !string.IsNullOrEmpty(ExistingKey(job.OptionId, job.Segment))) ||
                    (job.LocalRequestedBy == owner && job.Status is AudioGenerationStatus.Pending or AudioGenerationStatus.Processing)));
            var newWork = segments.Count(segment =>
            {
                var job = jobs.SingleOrDefault(g => g.OptionId == segment.OptionId && g.Segment == segment.Segment);
                if (job is null) { return request.Force || string.IsNullOrEmpty(ExistingKey(segment.OptionId, segment.Segment)); }
                return !Reuse(job) && !(job.LocalRequestedBy == owner && job.Status is AudioGenerationStatus.Pending or AudioGenerationStatus.Processing);
            });
            var pending = await OwnedQuestionJobs.CountAsync(g => g.Status == AudioGenerationStatus.Pending || g.Status == AudioGenerationStatus.Processing, ct);
            var materialPending = await repository.Jobs.CountAsync(j => j.LecturerId == owner && (j.Status == "PENDING" || j.Status == "PROCESSING" || j.Status == "UPLOADING"), ct);
            var scenarioPending = await OwnedScenarioJobs.CountAsync(j => j.Status == "Pending" || j.Status == "Processing", ct);
            if (newWork > 0 && pending + materialPending + scenarioPending + newWork > 1000)
            { throw Error(LocalTtsError.RateLimited, "Queue limit reached. Wait for existing jobs."); }
            var result = new List<TtsQuestionJobDto>();
            foreach (var segment in segments)
            {
                var job = jobs.SingleOrDefault(g => g.OptionId == segment.OptionId && g.Segment == segment.Segment);
                if (job is null)
                {
                    job = new QuestionAudioGeneration { QuestionId = questionId, OptionId = segment.OptionId, Segment = segment.Segment, CreatedAt = Now };
                    repository.Add(job);
                    if (!request.Force && !string.IsNullOrEmpty(ExistingKey(segment.OptionId, segment.Segment)))
                    {
                        job.Status = AudioGenerationStatus.Ready;
                        job.ContentSha256 = AudioGenerationText.Hash(segment.Text);
                        job.AudioStorageKey = ExistingKey(segment.OptionId, segment.Segment);
                        job.UpdatedAt = Now;
                        result.Add(QuestionJobDto(job));
                        continue;
                    }
                }
                else if (Reuse(job))
                {
                    result.Add(QuestionJobDto(job));
                    continue;
                }
                QuestionAudioGenerationScheduler.Reset(job, Now);
                job.ContentSha256 = AudioGenerationText.Hash(segment.Text);
                job.LocalRequestedBy = owner;
                job.LocalRequestKey = request.IdempotencyKey;
                job.LocalLanguage = voice.Language;
                job.LocalModelId = voice.ModelId;
                job.Voice = voice.VoiceId;
                job.ModelVersion = voice.ModelVersion;
                result.Add(QuestionJobDto(job));
            }
            await SaveQuestionJobsAsync(ct);
            return result;
        }, ct);

    private static TtsQuestionJobDto QuestionJobDto(QuestionAudioGeneration job) =>
        new(job.GenerationId, job.QuestionId, job.OptionId, job.Status.ToString(), job.OptionId.HasValue ? "Option" : job.Segment);

    private async Task SaveQuestionJobsAsync(CancellationToken ct)
    {
        try { await repository.SaveAsync(ct); }
        catch (DbUpdateConcurrencyException)
        { throw Error(LocalTtsError.Conflict, "Audio job changed. Refresh and retry."); }
    }

    private async Task<bool> IsQuestionJobAsync(Guid jobId, CancellationToken ct) =>
        await OwnedQuestionJobs.AnyAsync(g => g.GenerationId == jobId, ct);

    private async Task<bool> HasQuestionLeaseAsync(Guid agentId, CancellationToken ct) =>
        await OwnedQuestionJobs.AnyAsync(g => g.LocalAgentId == agentId && g.Status == AudioGenerationStatus.Processing && g.LockedUntil > Now, ct);

    private async Task<TtsClaimDto?> ClaimQuestionAsync(TtsAgentRegistration device, CancellationToken ct)
    {
        var candidates = await OwnedQuestionJobs.Include(g => g.Question).ThenInclude(q => q.Images).Include(g => g.Option)
            .Where(g => (g.Status == AudioGenerationStatus.Pending && g.NextAttemptAt <= Now) ||
                (g.Status == AudioGenerationStatus.Processing && g.LockedUntil <= Now))
            .OrderBy(g => g.NextAttemptAt).ThenBy(g => g.GenerationId).Take(1000).ToListAsync(ct);
        foreach (var job in candidates)
        {
            var voice = JobVoice(job);
            if (!SupportsQuestionModel(device, voice)) { continue; }
            var text = QuestionSpokenText.ForSegment(job.Question, job.Option, job.Segment);
            if (job.Question.Status == QuestionStatus.Archived || job.AttemptCount >= _settings.MaxAttempts || string.IsNullOrWhiteSpace(text) || text.Length > 100000)
            {
                job.Status = AudioGenerationStatus.Failed;
                job.LastError = job.Question.Status == QuestionStatus.Archived ? "QUESTION_ARCHIVED" :
                    job.AttemptCount >= _settings.MaxAttempts ? "LEASE_EXPIRED" : "INVALID_NARRATION";
                job.LocalLeaseHash = null;
                job.LockedUntil = null;
                job.UpdatedAt = Now;
                job.Version = Guid.NewGuid();
                continue;
            }
            var lease = Secret();
            job.ContentSha256 = AudioGenerationText.Hash(text);
            job.Status = AudioGenerationStatus.Processing;
            job.AttemptCount++;
            job.LocalAgentId = device.Id;
            job.LocalLeaseHash = Hash(lease);
            job.LocalUploadKey = null;
            job.LockedUntil = Now.AddSeconds(_settings.LeaseSeconds);
            job.Voice = voice.VoiceId;
            job.ModelVersion = voice.ModelVersion;
            job.LocalLanguage = voice.Language;
            job.LocalModelId = voice.ModelId;
            job.LastError = null;
            job.UpdatedAt = Now;
            job.Version = Guid.NewGuid();
            await SaveQuestionJobsAsync(ct);
            return new(job.GenerationId, null, lease, job.LockedUntil.Value, text,
                job.Voice, 1, voice.ModelId, job.ModelVersion,
                job.OptionId.HasValue ? "QuestionOption" : "Question", job.QuestionId, job.OptionId, voice.Language);
        }
        await SaveQuestionJobsAsync(ct);
        return null;
    }

    private async Task<QuestionAudioGeneration> LeasedQuestionAsync(Guid agentId, Guid jobId, string token, CancellationToken ct, bool completed = false)
    {
        await DeviceAsync(agentId, ct);
        var job = await OwnedQuestionJobs.Include(g => g.Question).ThenInclude(q => q.Images).Include(g => g.Option)
            .SingleOrDefaultAsync(g => g.GenerationId == jobId && g.LocalAgentId == agentId, ct)
            ?? throw Error(LocalTtsError.NotFound, "Job not found.");
        var text = QuestionSpokenText.ForSegment(job.Question, job.Option, job.Segment);
        if (string.IsNullOrEmpty(token) || token.Length > 128 || job.LocalLeaseHash != Hash(token) ||
            job.Question.Status == QuestionStatus.Archived || job.ContentSha256 != AudioGenerationText.Hash(text) ||
            (!(completed && job.Status == AudioGenerationStatus.Ready) &&
                (job.Status != AudioGenerationStatus.Processing || job.LockedUntil <= Now)))
        { throw Error(LocalTtsError.Conflict, "Job lease is stale, expired or cancelled."); }
        return job;
    }

    private async Task<TtsLeaseDto> RenewQuestionAsync(Guid agentId, Guid jobId, string token, CancellationToken ct)
    {
        var job = await LeasedQuestionAsync(agentId, jobId, token, ct);
        job.LockedUntil = Now.AddSeconds(_settings.LeaseSeconds);
        job.Version = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
        return new(job.LockedUntil.Value);
    }

    private async Task<TtsLinkDto> UploadQuestionAsync(Guid agentId, Guid jobId, string token, CancellationToken ct)
    {
        var job = await LeasedQuestionAsync(agentId, jobId, token, ct);
        job.LocalUploadKey ??= $"tts-staging/questions/{job.QuestionId}/{job.GenerationId}/{Guid.NewGuid():N}.wav";
        var expiry = Now.AddMinutes(2);
        if (expiry > job.LockedUntil) { expiry = job.LockedUntil.Value; }
        var url = await storage.GetUploadUrlAsync(QuestionBucket, job.LocalUploadKey, expiry, ct);
        job.Version = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
        return new(url, expiry);
    }

    private async Task CompleteQuestionAsync(Guid agentId, Guid jobId, string token, CancellationToken ct)
    {
        var job = await LeasedQuestionAsync(agentId, jobId, token, ct, completed: true);
        if (job.Status == AudioGenerationStatus.Ready) { return; }
        if (job.LocalUploadKey is null) { throw Error(LocalTtsError.Conflict, "Upload required before completion."); }
        if (JobVoice(job).ModelId == "smoke" || job.ModelVersion?.StartsWith("smoke", StringComparison.OrdinalIgnoreCase) == true)
        { throw Error(LocalTtsError.Conflict, "Smoke audio cannot be published."); }
        var bytes = await storage.ReadWaveAsync(QuestionBucket, job.LocalUploadKey, ct);
        var duration = LocalTtsWave.Validate(bytes);
        var prefix = (audioSettings?.Value ?? new()).KeyPrefix.Trim('/');
        var key = $"{prefix}/questions/{job.QuestionId}/local-tts/{job.GenerationId}/{Guid.NewGuid():N}.wav";
        await storage.SealAsync(QuestionBucket, key, bytes, ct);
        if (job.LockedUntil <= Now) { throw Error(LocalTtsError.Conflict, "Lease expired during verification."); }
        IStoredAudio audio;
        if (job.OptionId.HasValue)
        {
            var existing = await repository.OptionAudio.SingleOrDefaultAsync(a => a.OptionId == job.OptionId, ct);
            audio = existing ?? new QuestionOptionAudio { OptionId = job.OptionId.Value };
            if (existing is null) { repository.Add((QuestionOptionAudio)audio); }
        }
        else
        {
            var existing = await repository.QuestionAudio.SingleOrDefaultAsync(a => a.QuestionId == job.QuestionId && a.Segment == job.Segment, ct);
            audio = existing ?? new QuestionAudio { QuestionId = job.QuestionId, Segment = job.Segment };
            if (existing is null) { repository.Add((QuestionAudio)audio); }
        }
        audio.Bucket = QuestionBucket;
        audio.ObjectKey = key;
        audio.OriginalFileName = $"tts-{job.GenerationId}.wav";
        audio.ContentType = "audio/wav";
        audio.SizeBytes = bytes.LongLength;
        audio.ContentSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        audio.UploadedAt = Now;
        audio.Revision = Guid.NewGuid();
        if (job.Question.Status == QuestionStatus.Active) { QuestionEligibility.InvalidateApproval(job.Question); }
        job.Status = AudioGenerationStatus.Ready;
        job.AudioStorageKey = key;
        job.AudioDurationSeconds = (decimal)duration;
        job.LastError = null;
        job.LockedUntil = null;
        job.UpdatedAt = Now;
        job.Version = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
    }

    private async Task FailQuestionAsync(Guid agentId, Guid jobId, string token, bool retryable, CancellationToken ct)
    {
        var job = await LeasedQuestionAsync(agentId, jobId, token, ct);
        job.Status = retryable && job.AttemptCount < _settings.MaxAttempts ? AudioGenerationStatus.Pending : AudioGenerationStatus.Failed;
        job.LastError = "AGENT_GENERATION_FAILED";
        job.LocalLeaseHash = null;
        job.LocalUploadKey = null;
        job.LockedUntil = null;
        job.NextAttemptAt = Now;
        job.UpdatedAt = Now;
        job.Version = Guid.NewGuid();
        await SaveQuestionJobsAsync(ct);
    }
}
