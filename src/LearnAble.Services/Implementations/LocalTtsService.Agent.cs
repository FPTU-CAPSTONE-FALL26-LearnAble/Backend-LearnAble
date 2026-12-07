using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class LocalTtsService
{
    public Task<TtsPairDto> RegisterAsync(string deviceName, string agentVersion, string modelVersion, string capabilities, CancellationToken ct) => Locked(async () =>
    {
        var owner = Lecturer;
        if (new[] { deviceName, agentVersion, modelVersion }.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 100) || capabilities.Length > 1000)
        { throw Error(LocalTtsError.InvalidRequest, "Invalid device details."); }
        if (await repository.Agents.CountAsync(a => a.LecturerId == owner && a.RevokedAt == null && a.ExpiresAt > Now, ct) >= 5)
        { throw Error(LocalTtsError.Conflict, "Revoke an existing device before pairing another (limit 5)."); }
        var token = Secret();
        var device = new TtsAgentRegistration
        {
            LecturerId = owner,
            UniversityId = access.UniversityId ?? throw Error(LocalTtsError.Forbidden, "University required."),
            SecurityVersion = access.SecurityVersion ?? 0,
            DeviceName = deviceName,
            AgentVersion = agentVersion,
            ModelVersion = modelVersion,
            Capabilities = capabilities,
            TokenHash = Hash(token),
            ExpiresAt = Now.AddHours(8),
            LastSeenAt = Now
        };
        repository.Add(device);
        await repository.SaveAsync(ct);
        return new TtsPairDto(device.Id, token, device.ExpiresAt);
    }, ct);

    public async Task<TtsIdentityDto?> AuthenticateAsync(string token, CancellationToken ct)
    {
        if (token.Length != 64 || token.Any(c => !Uri.IsHexDigit(c))) { return null; }
        var device = await repository.AuthenticateAsync(Hash(token), Now, ct);
        return device is null ? null : new(device.Id, device.LecturerId, device.UniversityId, device.SecurityVersion);
    }

    public async Task<IReadOnlyList<TtsDeviceDto>> DevicesAsync(CancellationToken ct)
    {
        var owner = Lecturer;
        return await repository.Agents.Where(a => a.LecturerId == owner).OrderByDescending(a => a.LastSeenAt).Take(100)
            .Select(a => new TtsDeviceDto(a.Id, a.DeviceName, a.AgentVersion, a.ModelVersion, a.Capabilities, a.LastSeenAt, a.ExpiresAt, a.RevokedAt)).ToListAsync(ct);
    }

    public async Task RevokeAsync(Guid agentId, CancellationToken ct)
    {
        await Locked(async () =>
        {
            var owner = Lecturer;
            var device = await repository.Agents.SingleOrDefaultAsync(a => a.Id == agentId && a.LecturerId == owner, ct)
                ?? throw Error(LocalTtsError.NotFound, "Device not found.");
            device.RevokedAt = Now;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }

    private async Task<TtsAgentRegistration> DeviceAsync(Guid id, CancellationToken ct)
    {
        var device = await repository.Agents.SingleOrDefaultAsync(a => a.Id == id && a.LecturerId == Owner &&
            a.UniversityId == access.UniversityId && a.RevokedAt == null && a.ExpiresAt > Now, ct)
            ?? throw Error(LocalTtsError.Unauthenticated, "Device credentials expired or revoked.");
        device.LastSeenAt = Now;
        return device;
    }

    public async Task DeviceHeartbeatAsync(Guid agentId, string modelVersion, string capabilities, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(modelVersion) || modelVersion.Length > 100 || capabilities.Length > 1000)
        { throw Error(LocalTtsError.InvalidRequest, "Invalid device details."); }
        await Locked(async () =>
        {
            var device = await DeviceAsync(agentId, ct);
            device.ModelVersion = modelVersion;
            device.Capabilities = capabilities;
            device.LastSeenAt = Now;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }

    public Task<TtsClaimDto?> ClaimAsync(Guid agentId, CancellationToken ct) => Locked<TtsClaimDto?>(async () =>
    {
        var device = await DeviceAsync(agentId, ct);
        device.LastSeenAt = Now;
        var stale = await repository.Jobs.Include(j => j.Audio).ThenInclude(a => a.Slide).ThenInclude(s => s.Material)
            .Where(j => j.LecturerId == Owner && (j.Status == "PENDING" || j.Status == "PROCESSING" || j.Status == "UPLOADING") &&
                ((j.Status != "PENDING" && j.LeaseExpiresAt <= Now) || j.Audio.Slide.SourceHash != j.Audio.Slide.Material.FileSha256))
            .Take(1000).ToListAsync(ct);
        foreach (var job in stale)
        {
            var obsolete = job.Audio.Slide.SourceHash != job.Audio.Slide.Material.FileSha256;
            job.Status = obsolete ? "CANCELLED" : job.AttemptCount >= _settings.MaxAttempts ? "FAILED" : "PENDING";
            job.Audio.Status = job.Status == "PENDING" ? "PENDING" : "FAILED";
            job.ErrorCode = obsolete ? "SOURCE_REPLACED" : "LEASE_EXPIRED";
            job.LeaseHash = null;
            job.UploadKey = null;
        }
        await repository.SaveAsync(ct);
        if (await HasQuestionLeaseAsync(agentId, ct) || await HasScenarioLeaseAsync(agentId, ct)) { return null; }
        if (await repository.Jobs.AnyAsync(j => j.LecturerId == Owner && j.AgentId == agentId && (j.Status == "PROCESSING" || j.Status == "UPLOADING"), ct))
        { return null; }
        var next = await repository.Jobs.Include(j => j.Audio).ThenInclude(a => a.Slide).ThenInclude(s => s.Material)
            .Where(j => j.LecturerId == Owner && j.Status == "PENDING" && j.AttemptCount < _settings.MaxAttempts &&
                j.Audio.ModelVersion == device.ModelVersion && j.Audio.Slide.SourceHash == j.Audio.Slide.Material.FileSha256 && j.Audio.Slide.Material.UploadedBy == Owner)
            .OrderBy(j => j.CreatedAt).ThenBy(j => j.Id).FirstOrDefaultAsync(ct);
        var scenario = await NextScenarioAsync(device, ct);
        if (scenario is not null)
        {
            var questionTimes = await OwnedQuestionJobs.Where(g =>
                    g.Status == LearnAble.BE.Repositories.Enums.AudioGenerationStatus.Pending && g.NextAttemptAt <= Now ||
                    g.Status == LearnAble.BE.Repositories.Enums.AudioGenerationStatus.Processing && g.LockedUntil <= Now)
                .OrderBy(g => g.NextAttemptAt).Take(1000).ToListAsync(ct);
            var questionTime = questionTimes.Where(g => SupportsQuestionModel(device, JobVoice(g)))
                .Select(g => (DateTimeOffset?)g.NextAttemptAt).FirstOrDefault();
            if ((next is null || scenario.NextAttemptAt <= next.CreatedAt) && (questionTime is null || scenario.NextAttemptAt <= questionTime))
            { return await ClaimScenarioAsync(device, scenario, ct); }
        }
        if (next is null)
        {
            var question = await ClaimQuestionAsync(device, ct);
            return question ?? (scenario is null ? null : await ClaimScenarioAsync(device, scenario, ct));
        }
        var lease = Secret();
        next.AgentId = agentId;
        next.AttemptCount++;
        next.LeaseHash = Hash(lease);
        next.LeaseExpiresAt = Now.AddSeconds(_settings.LeaseSeconds);
        next.Status = "PROCESSING";
        next.ErrorCode = null;
        next.StartedAt ??= Now;
        next.Audio.Status = "GENERATING";
        await repository.SaveAsync(ct);
        return new(next.Id, next.Audio.SlideId, lease, next.LeaseExpiresAt.Value, next.Audio.TextSnapshot,
            next.Audio.VoiceId, next.Audio.Speed, next.Audio.ModelId, next.Audio.ModelVersion);
    }, ct);

    private async Task<TtsGenerationJob> LeasedAsync(Guid deviceId, Guid jobId, string token, CancellationToken ct, bool completed = false)
    {
        await DeviceAsync(deviceId, ct);
        var job = await repository.Jobs.Include(j => j.Audio).ThenInclude(a => a.Slide).ThenInclude(s => s.Material)
            .SingleOrDefaultAsync(j => j.Id == jobId && j.LecturerId == Owner && j.AgentId == deviceId, ct)
            ?? throw Error(LocalTtsError.NotFound, "Job not found.");
        if (string.IsNullOrEmpty(token) || token.Length > 128 || job.LeaseHash != Hash(token) ||
            job.Audio.Slide.SourceHash != job.Audio.Slide.Material.FileSha256 || job.Audio.Slide.Material.UploadedBy != Owner ||
            (!(completed && job.Status == "COMPLETED") && (job.Status is not ("PROCESSING" or "UPLOADING") || job.LeaseExpiresAt <= Now)))
        { throw Error(LocalTtsError.Conflict, "Job lease is stale, expired or cancelled."); }
        return job;
    }

    public Task<TtsLeaseDto> RenewAsync(Guid agentId, Guid jobId, string leaseToken, CancellationToken ct) =>
        Locked(async () =>
        {
            if (await IsScenarioJobAsync(jobId, ct)) { return await RenewScenarioAsync(agentId, jobId, leaseToken, ct); }
            if (await IsQuestionJobAsync(jobId, ct)) { return await RenewQuestionAsync(agentId, jobId, leaseToken, ct); }
            var job = await LeasedAsync(agentId, jobId, leaseToken, ct);
            job.LeaseExpiresAt = Now.AddSeconds(_settings.LeaseSeconds);
            await repository.SaveAsync(ct);
            return new TtsLeaseDto(job.LeaseExpiresAt.Value);
        }, ct);

    public Task<TtsLinkDto> UploadAsync(Guid agentId, Guid jobId, string leaseToken, CancellationToken ct) => Locked(async () =>
    {
        if (await IsScenarioJobAsync(jobId, ct)) { return await UploadScenarioAsync(agentId, jobId, leaseToken, ct); }
        if (await IsQuestionJobAsync(jobId, ct)) { return await UploadQuestionAsync(agentId, jobId, leaseToken, ct); }
        var job = await LeasedAsync(agentId, jobId, leaseToken, ct);
        job.UploadKey ??= $"tts-staging/{job.Audio.Slide.MaterialId}/{job.Id}/{Guid.NewGuid():N}.wav";
        job.Status = "UPLOADING";
        var expiry = Now.AddMinutes(2);
        if (expiry > job.LeaseExpiresAt) { expiry = job.LeaseExpiresAt.Value; }
        var url = await storage.GetUploadUrlAsync(Bucket, job.UploadKey, expiry, ct);
        await repository.SaveAsync(ct);
        return new TtsLinkDto(url, expiry);
    }, ct);

    public async Task CompleteAsync(Guid agentId, Guid jobId, string leaseToken, CancellationToken ct)
    {
        await Locked(async () =>
        {
            if (await IsScenarioJobAsync(jobId, ct)) { await CompleteScenarioAsync(agentId, jobId, leaseToken, ct); return true; }
            if (await IsQuestionJobAsync(jobId, ct)) { await CompleteQuestionAsync(agentId, jobId, leaseToken, ct); return true; }
            var job = await LeasedAsync(agentId, jobId, leaseToken, ct, completed: true);
            if (job.Status == "COMPLETED") { return true; }
            if (job.Status != "UPLOADING" || job.UploadKey is null) { throw Error(LocalTtsError.Conflict, "Upload required before completion."); }
            var bytes = await storage.ReadWaveAsync(Bucket, job.UploadKey, ct);
            var duration = LocalTtsWave.Validate(bytes);
            if (job.LeaseExpiresAt <= Now) { throw Error(LocalTtsError.Conflict, "Lease expired during verification."); }
            var finalKey = $"materials/{job.Audio.Slide.MaterialId}/slides/{job.Audio.SlideId}/audio/{job.AudioId}/{Guid.NewGuid():N}.wav";
            await storage.SealAsync(Bucket, finalKey, bytes, ct);
            if (job.LeaseExpiresAt <= Now) { throw Error(LocalTtsError.Conflict, "Lease expired during final upload."); }
            job.Audio.ObjectKey = finalKey;
            job.Audio.DurationSeconds = duration;
            job.Audio.Status = "READY_FOR_REVIEW";
            job.Status = "COMPLETED";
            job.CompletedAt = Now;
            job.ErrorCode = null;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }

    public async Task FailAsync(Guid agentId, Guid jobId, string leaseToken, bool retryable, CancellationToken ct)
    {
        await Locked(async () =>
        {
            if (await IsScenarioJobAsync(jobId, ct)) { await FailScenarioAsync(agentId, jobId, leaseToken, retryable, ct); return true; }
            if (await IsQuestionJobAsync(jobId, ct)) { await FailQuestionAsync(agentId, jobId, leaseToken, retryable, ct); return true; }
            var job = await LeasedAsync(agentId, jobId, leaseToken, ct);
            job.Status = retryable && job.AttemptCount < _settings.MaxAttempts ? "PENDING" : "FAILED";
            job.Audio.Status = job.Status == "PENDING" ? "PENDING" : "FAILED";
            job.ErrorCode = "AGENT_GENERATION_FAILED";
            job.LeaseHash = null;
            job.LeaseExpiresAt = null;
            job.UploadKey = null;
            await repository.SaveAsync(ct);
            return true;
        }, ct);
    }
}
