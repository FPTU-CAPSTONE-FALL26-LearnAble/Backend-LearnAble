using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class ExamPaperScenarioService(IExamPaperScenarioRepository repository, IUniversityAccessContext access,
    IAudioObjectStorage storage, TimeProvider time) : IExamPaperScenarioService
{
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

    public async Task<ExamScenarioAudioDto> GetAudioAsync(Guid id, bool retry, CancellationToken ct)
    {
        var paper = await repository.PaperAsync(id, ct);
        if (paper is null || access.Role != "Lecturer" || access.UserId != paper.ExamSubject.CreatedBy ||
            access.UniversityId != paper.ExamSubject.Subject.UniversityId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Exam paper not found.");
        }
        if (retry)
        {
            if (paper.Status != ExamPaperStatus.Draft || paper.PublishedAt.HasValue || string.IsNullOrWhiteSpace(paper.Scenario))
            {
                throw new ExamAuthoringException(ExamError.Conflict, "Only Draft papers with a scenario can queue audio.");
            }
            await QueueAsync(paper, ct);
            var pending = await repository.JobAsync(id, ct);
            var existing = await repository.AudioAsync(id, ct);
            var missing = pending?.Status == "Ready" && (existing is null || !await storage.ExistsAsync(existing.Bucket, existing.ObjectKey, ct));
            if (pending is { Status: "Failed" } || missing)
            {
                pending!.Status = "Pending"; pending.Attempts = 0; pending.Revision = Guid.NewGuid();
                pending.NextAttemptAt = time.GetUtcNow(); pending.ErrorCode = null;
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
        return new(job?.Status == "Ready" && !ready ? "Missing" : job?.Status ?? "Missing", job?.ErrorCode, playback);
    }
}
