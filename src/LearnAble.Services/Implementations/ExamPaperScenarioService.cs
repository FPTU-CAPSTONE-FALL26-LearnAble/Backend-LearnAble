using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class ExamPaperScenarioService(IExamPaperScenarioRepository repository, IUniversityAccessContext access,
    IAudioObjectStorage storage, TimeProvider time, IOptions<LocalTtsSettings>? settings = null,
    ILocalTtsRepository? localRepository = null) : IExamPaperScenarioService
{
    private LocalTtsSettings Settings => settings?.Value ?? new();
    public async Task QueueAsync(ExamPaper paper, CancellationToken ct)
    {
        if (paper.Scenario?.Length > 50000 || paper.Instructions?.Length > 10000)
        {
            throw new InvalidRequestException("Scenario is limited to 50000 characters and instructions to 10000.");
        }
        paper.Scenario = string.IsNullOrWhiteSpace(paper.Scenario) ? null : paper.Scenario.Trim();
        paper.Instructions = string.IsNullOrWhiteSpace(paper.Instructions) ? null : paper.Instructions.Trim();
        var hash = AudioGenerationText.Hash(paper.Scenario ?? "");
        var job = await repository.JobAsync(paper.ExamPaperId, ct);
        if (job?.SourceHash == hash) { return; }
        if (paper.Scenario is not null && localRepository is not null)
        {
            var owner = paper.ExamSubject?.CreatedBy ?? access.UserId
                ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam paper owner not found.");
            var pending = await localRepository.ScenarioJobs.CountAsync(j => j.Paper.ExamSubject.CreatedBy == owner &&
                (j.Status == "Pending" || j.Status == "Processing"), ct);
            pending += await localRepository.QuestionJobs.CountAsync(j => j.LocalRequestedBy == owner &&
                (j.Status == AudioGenerationStatus.Pending || j.Status == AudioGenerationStatus.Processing), ct);
            pending += await localRepository.Jobs.CountAsync(j => j.LecturerId == owner &&
                (j.Status == "PENDING" || j.Status == "PROCESSING" || j.Status == "UPLOADING"), ct);
            if (pending >= 1000 && job?.Status is not ("Pending" or "Processing"))
            { throw new ExamAuthoringException(ExamError.Conflict, "Audio queue limit reached. Wait for existing jobs."); }
        }
        paper.ScenarioSnapshot = null;
        if (job is null)
        {
            if (paper.Scenario is null) { return; }
            job = new ExamPaperScenarioAudioGeneration { ExamPaperId = paper.ExamPaperId };
            repository.Add(job);
        }
        job.SourceHash = hash;
        job.Status = paper.Scenario is null ? "Cancelled" : "Pending";
        job.Revision = Guid.NewGuid();
        job.Attempts = 0;
        job.ErrorCode = null;
        job.LockedUntil = null;
        job.LocalAgentId = null; job.LocalLeaseHash = null; job.LocalUploadKey = null;
        if (paper.Scenario is not null)
        {
            var voice = ScenarioTts.Voice(job, Settings);
            job.VoiceId = voice.VoiceId; job.ModelId = voice.ModelId; job.ModelVersion = voice.ModelVersion;
        }
        job.NextAttemptAt = time.GetUtcNow();
    }

    public async Task<ExamScenarioSnapshot> FreezeAsync(ExamPaper paper, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paper.Scenario))
        {
            return new(null, paper.Instructions, paper.PreserveQuestionOrder, null);
        }
        var audio = await repository.AudioAsync(paper.ExamPaperId, ct);
        var job = await repository.JobAsync(paper.ExamPaperId, ct);
        if (audio is null || job?.Status != "Ready" || audio.SourceHash != AudioGenerationText.Hash(paper.Scenario) ||
            job.SourceHash != audio.SourceHash || !await storage.ExistsAsync(audio.Bucket, audio.ObjectKey, ct))
        {
            throw new ExamAuthoringException(ExamError.Conflict, "Scenario audio must be Ready and match the current scenario.");
        }
        return new(paper.Scenario, paper.Instructions, paper.PreserveQuestionOrder,
            new ExamAudio(audio.Bucket, audio.ObjectKey, "scenario.wav", audio.ContentType, audio.SizeBytes, audio.ContentSha256));
    }

    public async Task<ExamScenarioAudioDto> GetAudioAsync(Guid id, bool retry, CancellationToken ct, ScenarioAudioRetryDto? request = null)
    {
        var paper = await repository.PaperAsync(id, ct);
        if (paper is null || access.Role != "Lecturer" || access.UserId != paper.ExamSubject.CreatedBy ||
            access.UniversityId != paper.ExamSubject.Subject.UniversityId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Exam paper not found.");
        }
        if (retry)
        {
            var requestedVoice = request is null ? null : ScenarioTts.Resolve(Settings, request.Language, request.VoiceId);
            if (paper.Status != ExamPaperStatus.Draft || paper.PublishedAt.HasValue || string.IsNullOrWhiteSpace(paper.Scenario))
            {
                throw new ExamAuthoringException(ExamError.Conflict, "Only Draft papers with a scenario can queue audio.");
            }
            await QueueAsync(paper, ct);
            var pending = await repository.JobAsync(id, ct);
            var existing = await repository.AudioAsync(id, ct);
            if (pending is not null && requestedVoice is not null)
            {
                var different = pending.Language != requestedVoice.Language || pending.VoiceId != requestedVoice.VoiceId ||
                    pending.ModelId != requestedVoice.ModelId || pending.ModelVersion != requestedVoice.ModelVersion;
                if (different && (pending.Status is "Processing" or "Ready" || pending.Status == "Pending" && pending.Attempts > 0))
                { throw new ExamAuthoringException(ExamError.Conflict, "Scenario audio already exists with a different voice. Change the scenario or finish the current job first."); }
                if (different)
                {
                    pending.Language = requestedVoice.Language; pending.VoiceId = requestedVoice.VoiceId;
                    pending.ModelId = requestedVoice.ModelId; pending.ModelVersion = requestedVoice.ModelVersion;
                    pending.Revision = Guid.NewGuid();
                }
            }
            var missing = pending?.Status == "Ready" && (existing is null || !await storage.ExistsAsync(existing.Bucket, existing.ObjectKey, ct));
            if (pending is { Status: "Failed" or "Cancelled" } || missing)
            {
                pending!.Status = "Pending"; pending.Attempts = 0; pending.Revision = Guid.NewGuid();
                pending.NextAttemptAt = time.GetUtcNow(); pending.ErrorCode = null;
                pending.LocalAgentId = null; pending.LocalLeaseHash = null; pending.LocalUploadKey = null; pending.LockedUntil = null;
                var voice = ScenarioTts.Voice(pending, Settings);
                pending.ModelId = voice.ModelId; pending.ModelVersion = voice.ModelVersion; pending.VoiceId = voice.VoiceId;
            }
            await repository.SaveAsync(ct);
        }
        var job = await repository.JobAsync(id, ct);
        var audio = await repository.AudioAsync(id, ct);
        var expires = time.GetUtcNow().AddMinutes(10);
        var ready = job?.Status == "Ready" && audio is not null && audio.SourceHash == AudioGenerationText.Hash(paper.Scenario ?? "") &&
            await storage.ExistsAsync(audio.Bucket, audio.ObjectKey, ct);
        var playback = ready
            ? new AttemptPlaybackDto(await storage.GetReadUrlAsync(audio!.Bucket, audio.ObjectKey, expires, ct), expires) : null;
        var status = job?.Status == "Ready" && !ready ? "Missing" : job?.Status ?? "Missing";
        if (status == "Processing" && job?.LockedUntil <= time.GetUtcNow()) { status = "Pending"; }
        return new(status, job?.ErrorCode, playback,
            JobId: job?.JobId, WaitingReason: await WaitingReasonAsync(job, ct), LeaseExpiresAt: job?.LockedUntil);
    }

    private async Task<string?> WaitingReasonAsync(ExamPaperScenarioAudioGeneration? job, CancellationToken ct)
    {
        if (job is null || localRepository is null || (job.Status != "Pending" && !(job.Status == "Processing" && job.LockedUntil <= time.GetUtcNow()))) { return null; }
        var now = time.GetUtcNow();
        if (job.NextAttemptAt > now) { return "RETRY_BACKOFF"; }
        var agents = await localRepository.Agents.Where(a => a.LecturerId == access.UserId && a.UniversityId == access.UniversityId &&
            a.RevokedAt == null && a.ExpiresAt > now && a.LastSeenAt > now.AddMinutes(-2)).ToListAsync(ct);
        if (agents.Count == 0) { return "AGENT_OFFLINE"; }
        LearnAble.BE.Services.DTOs.TtsQuestionVoiceDto voice;
        try { voice = ScenarioTts.Voice(job, Settings); }
        catch (ExamAuthoringException) { return "MODEL_NOT_CONFIGURED"; }
        if ((job.ModelId is not null && job.ModelId != voice.ModelId) ||
            (job.ModelVersion is not null && job.ModelVersion != voice.ModelVersion)) { return "MODEL_NOT_CONFIGURED"; }
        var supported = agents.Where(a => ScenarioTts.Supports(a, voice)).Select(a => a.Id).ToArray();
        if (supported.Length == 0) { return "AGENT_NOT_COMPATIBLE"; }
        foreach (var id in supported)
        {
            var busy = await localRepository.ScenarioJobs.AnyAsync(j => j.LocalAgentId == id && j.Status == "Processing" && j.LockedUntil > now, ct) ||
                await localRepository.QuestionJobs.AnyAsync(j => j.LocalAgentId == id && j.Status == AudioGenerationStatus.Processing && j.LockedUntil > now, ct) ||
                await localRepository.Jobs.AnyAsync(j => j.AgentId == id && (j.Status == "PROCESSING" || j.Status == "UPLOADING") && j.LeaseExpiresAt > now, ct);
            if (!busy) { return "AWAITING_AGENT_CLAIM"; }
        }
        return "AGENT_BUSY";
    }
}
