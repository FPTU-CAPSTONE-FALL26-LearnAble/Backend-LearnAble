using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class LocalTtsService(ILocalTtsRepository repository, ILocalTtsStorage storage,
    IUniversityAccessContext access, IOptions<LocalTtsSettings> settings, IOptions<S3MaterialSettings> materialSettings,
    TimeProvider clock, IOptions<S3AudioSettings>? audioSettings = null) : ILocalTtsService
{
    private readonly LocalTtsSettings _settings = settings.Value;
    private DateTimeOffset Now => clock.GetUtcNow();
    private string Bucket => materialSettings.Value.BucketName;
    private Guid Owner => access.UserId ?? throw Error(LocalTtsError.Unauthenticated, "Authentication required.");
    private Guid Lecturer => access.Role == "Lecturer" ? Owner : throw Error(LocalTtsError.Forbidden, "Lecturer access required.");
    private static LocalTtsException Error(LocalTtsError error, string message) => new(error, message);
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private IQueryable<MaterialSlide> CurrentPages => repository.Slides.Where(s => s.SourceHash == s.Material.FileSha256);
    private Task<T> Locked<T>(Func<Task<T>> action, CancellationToken ct) => repository.LockedAsync(Owner, action, ct);
    private async Task<MaterialSlide> PageAsync(Guid id, CancellationToken ct)
    {
        var owner = Lecturer;
        return await CurrentPages.Include(s => s.Material).SingleOrDefaultAsync(s => s.Id == id && s.Material.UploadedBy == owner, ct)
            ?? throw Error(LocalTtsError.NotFound, "Page not found.");
    }
    private static TtsAudioDto AudioDto(SlideAudio a) => new(a.Id, a.Version, a.TextSnapshot, a.VoiceId, a.Speed,
        a.ModelId, a.ModelVersion, a.Status, a.DurationSeconds, a.CreatedAt, a.ApprovedAt);
    private static TtsJobDto JobDto(TtsGenerationJob j) => new(j.Id, j.Audio.SlideId, j.AudioId, j.Audio.Version,
        j.Status, j.AttemptCount, j.ErrorCode, j.LeaseExpiresAt, j.BatchId);
    public TtsOptionsDto Options() => new(_settings.ModelId, _settings.ModelVersion, _settings.VoiceId, 1, QuestionVoices());

    public async Task<IReadOnlyList<TtsPageDto>> PagesAsync(Guid materialId, CancellationToken ct)
    {
        var owner = Lecturer;
        var pages = await CurrentPages.Include(s => s.Material).Where(s => s.MaterialId == materialId && s.Material.UploadedBy == owner)
            .OrderBy(s => s.PageNumber).ToListAsync(ct);
        if (pages.Count == 0) { throw Error(LocalTtsError.NotFound, "No extracted pages or slides found for this material."); }
        var ids = pages.Select(s => s.Id).ToArray();
        var audio = await repository.Audio.AsNoTracking().Where(a => ids.Contains(a.SlideId)).OrderByDescending(a => a.Version).ToListAsync(ct);
        return pages.Select(s => new TtsPageDto(s.Id, s.PageNumber, s.Material.MaterialType == MaterialType.PPTX ? "Slide" : "Page", s.OriginalText, s.TtsText, s.ExtractionStatus,
            s.PublishedAudioId, audio.Where(a => a.SlideId == s.Id).Select(AudioDto).ToArray())).ToArray();
    }

    public async Task EditAsync(Guid slideId, string text, CancellationToken ct)
    {
        if (text is null || text.Length > 100000) { throw Error(LocalTtsError.InvalidRequest, "Narration must be at most 100000 characters."); }
        await Locked(async () =>
        {
            var page = await PageAsync(slideId, ct);
            page.TtsText = text;
            page.UpdatedAt = Now;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }

    private void Validate(TtsGenerateDto request, string text)
    {
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(text) || text.Length > 100000)
        { throw Error(LocalTtsError.InvalidRequest, "Supply an idempotency UUID and 1–100000 narration characters."); }
        if (request.VoiceId != _settings.VoiceId || request.Speed != 1)
        { throw Error(LocalTtsError.InvalidRequest, "Only the configured voice and synthesis speed 1.0 are supported. Playback speed is a player setting."); }
        if ((_settings.ModelId == "smoke" || _settings.ModelVersion.StartsWith("smoke", StringComparison.OrdinalIgnoreCase)) && !_settings.AllowSmokeModel)
        { throw Error(LocalTtsError.Conflict, "Smoke generation is disabled."); }
    }

    public Task<TtsJobDto> GenerateAsync(Guid slideId, TtsGenerateDto request, CancellationToken ct) =>
        Locked(() => QueueAsync(slideId, request, null, ct), ct);

    private async Task<TtsJobDto> QueueAsync(Guid slideId, TtsGenerateDto request, Guid? batchId, CancellationToken ct)
    {
        var page = await PageAsync(slideId, ct);
        var text = request.Text ?? page.TtsText;
        Validate(request, text);
        var prior = await repository.Jobs.Include(j => j.Audio).SingleOrDefaultAsync(j => j.LecturerId == Owner && j.RequestKey == request.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (prior.Audio.SlideId != slideId || prior.Audio.TextSnapshot != text || prior.Audio.VoiceId != request.VoiceId || prior.Audio.Speed != request.Speed)
            { throw Error(LocalTtsError.Conflict, "Idempotency key already belongs to different generation parameters."); }
            return JobDto(prior);
        }
        if (await repository.Jobs.CountAsync(j => j.LecturerId == Owner && (j.Status == "PENDING" || j.Status == "PROCESSING" || j.Status == "UPLOADING"), ct) +
            await OwnedQuestionJobs.CountAsync(j => j.Status == AudioGenerationStatus.Pending || j.Status == AudioGenerationStatus.Processing, ct) +
            await OwnedScenarioJobs.CountAsync(j => j.Status == "Pending" || j.Status == "Processing", ct) >= 1000)
        { throw Error(LocalTtsError.RateLimited, "Queue limit reached. Wait for or cancel existing jobs."); }
        var version = (await repository.Audio.Where(a => a.SlideId == slideId).MaxAsync(a => (int?)a.Version, ct) ?? 0) + 1;
        var audio = new SlideAudio
        {
            SlideId = slideId,
            Version = version,
            TextSnapshot = text,
            VoiceId = request.VoiceId,
            Speed = request.Speed,
            ModelId = _settings.ModelId,
            ModelVersion = _settings.ModelVersion,
            CreatedBy = Owner,
            CreatedAt = Now
        };
        var job = new TtsGenerationJob
        {
            Audio = audio,
            AudioId = audio.Id,
            LecturerId = Owner,
            RequestKey = request.IdempotencyKey,
            BatchId = batchId,
            CreatedAt = Now
        };
        repository.Add(job);
        await repository.SaveAsync(ct);
        return JobDto(job);
    }

    public Task<TtsBatchDto> GenerateAllAsync(Guid materialId, Guid batchKey, Guid[]? slideIds, string voiceId, decimal speed, CancellationToken ct) => Locked(async () =>
    {
        var owner = Lecturer;
        if (batchKey == Guid.Empty || slideIds?.Length > 1000) { throw Error(LocalTtsError.InvalidRequest, "Supply a batch UUID and at most 1000 selected pages."); }
        var eligible = await CurrentPages.Where(s => s.MaterialId == materialId && s.Material.UploadedBy == owner).OrderBy(s => s.PageNumber).ToListAsync(ct);
        if (eligible.Count == 0) { throw Error(LocalTtsError.NotFound, "Material pages not found."); }
        if (slideIds is not null && slideIds.Any(id => !eligible.Any(s => s.Id == id))) { throw Error(LocalTtsError.NotFound, "Selected page not found."); }
        var selected = eligible.Where(s => slideIds is null ? !string.IsNullOrWhiteSpace(s.TtsText) : slideIds.Contains(s.Id)).ToArray();
        if (selected.Length == 0)
        {
            throw Error(LocalTtsError.InvalidRequest, "No pages with narration text were selected. Add narration text and select at least one page before generating audio.");
        }
        foreach (var page in selected) { Validate(new(null, voiceId, speed, batchKey), page.TtsText); }
        var jobs = new List<TtsJobDto>();
        foreach (var page in selected)
        {
            var key = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{batchKey:N}:{page.Id:N}"))[..16]);
            jobs.Add(await QueueAsync(page.Id, new(null, voiceId, speed, key), batchKey, ct));
        }
        return new TtsBatchDto(batchKey, jobs);
    }, ct);

    public async Task<TtsJobDto> JobAsync(Guid jobId, CancellationToken ct)
    {
        var owner = Lecturer;
        var job = await repository.Jobs.Include(j => j.Audio).SingleOrDefaultAsync(j => j.Id == jobId && j.LecturerId == owner, ct)
            ?? throw Error(LocalTtsError.NotFound, "Job not found.");
        return JobDto(job);
    }

    public async Task CancelAsync(Guid jobId, CancellationToken ct)
    {
        await Locked(async () =>
        {
            var owner = Lecturer;
            var job = await repository.Jobs.Include(j => j.Audio).SingleOrDefaultAsync(j => j.Id == jobId && j.LecturerId == owner, ct)
                ?? throw Error(LocalTtsError.NotFound, "Job not found.");
            if (job.Status == "COMPLETED") { throw Error(LocalTtsError.Conflict, "Completed jobs cannot be cancelled."); }
            job.Status = "CANCELLED";
            job.Audio.Status = "FAILED";
            job.LeaseHash = null;
            job.LeaseExpiresAt = null;
            job.CompletedAt = Now;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }

    public async Task<TtsBatchDto> BatchAsync(Guid batchId, CancellationToken ct)
    {
        var owner = Lecturer;
        var jobs = await repository.Jobs.Include(j => j.Audio).Where(j => j.BatchId == batchId && j.LecturerId == owner)
            .OrderBy(j => j.CreatedAt).ThenBy(j => j.Id).Take(1000).ToListAsync(ct);
        if (jobs.Count == 0) { throw Error(LocalTtsError.NotFound, "Batch not found."); }
        return new(batchId, jobs.Select(JobDto).ToArray());
    }

    public async Task<IReadOnlyList<TtsAudioDto>> VersionsAsync(Guid slideId, CancellationToken ct)
    {
        await PageAsync(slideId, ct);
        return (await repository.Audio.Where(a => a.SlideId == slideId).OrderByDescending(a => a.Version).ToListAsync(ct)).Select(AudioDto).ToArray();
    }

    public async Task ApproveAsync(Guid slideId, Guid audioId, CancellationToken ct)
    {
        await Locked(async () =>
        {
            var page = await PageAsync(slideId, ct);
            var audio = await repository.Audio.SingleOrDefaultAsync(a => a.Id == audioId && a.SlideId == slideId, ct)
                ?? throw Error(LocalTtsError.NotFound, "Audio not found.");
            if (audio.Status is not ("READY_FOR_REVIEW" or "APPROVED") || audio.ObjectKey is null)
            { throw Error(LocalTtsError.Conflict, "Only completed audio can be approved."); }
            if (audio.ModelId == "smoke" || audio.ModelVersion.StartsWith("smoke", StringComparison.OrdinalIgnoreCase))
            { throw Error(LocalTtsError.Conflict, "Smoke audio cannot be published."); }
            page.PublishedAudioId = audioId; // Single atomic publication pointer, preserving history.
            page.UpdatedAt = Now;
            audio.Status = "APPROVED";
            audio.ApprovedAt ??= Now;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }

    private async Task<TtsLinkDto> LinkAsync(SlideAudio audio, CancellationToken ct)
    {
        if (audio.ObjectKey is null) { throw Error(LocalTtsError.Conflict, "Audio is not ready."); }
        var expiry = Now.AddMinutes(5);
        return new(await storage.GetReadUrlAsync(Bucket, audio.ObjectKey, expiry, ct), expiry);
    }

    public async Task<TtsLinkDto> PreviewAsync(Guid slideId, Guid audioId, CancellationToken ct)
    {
        await PageAsync(slideId, ct);
        var audio = await repository.Audio.SingleOrDefaultAsync(a => a.SlideId == slideId && a.Id == audioId, ct)
            ?? throw Error(LocalTtsError.NotFound, "Audio not found.");
        return await LinkAsync(audio, ct);
    }

    public async Task<IReadOnlyList<TtsStudentPageDto>> StudentPagesAsync(Guid materialId, CancellationToken ct)
    {
        if (access.Role != "Student") { throw Error(LocalTtsError.Forbidden, "Student access required."); }
        return await CurrentPages.Where(s => s.MaterialId == materialId && s.Material.Status == MaterialStatus.Published)
            .OrderBy(s => s.PageNumber).Select(s => new TtsStudentPageDto(s.Id, s.PageNumber, s.PublishedAudioId != null)).ToListAsync(ct);
    }

    public async Task<TtsPlaybackDto> PublishedAsync(Guid slideId, CancellationToken ct)
    {
        if (access.Role != "Student") { throw Error(LocalTtsError.Forbidden, "Student access required."); }
        var page = await CurrentPages.SingleOrDefaultAsync(s => s.Id == slideId && s.Material.Status == MaterialStatus.Published, ct)
            ?? throw Error(LocalTtsError.NotFound, "Published material page not found.");
        if (page.PublishedAudioId is null) { return new("NotGenerated", null); }
        var audio = await repository.Audio.SingleAsync(a => a.Id == page.PublishedAudioId && a.SlideId == slideId && a.Status == "APPROVED", ct);
        return new("Published", await LinkAsync(audio, ct));
    }
}
