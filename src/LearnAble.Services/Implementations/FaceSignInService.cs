using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class FaceSignInService(IFaceSignInRepository repository, IFaceEmbeddingEngine engine,
    IFaceLivenessChecker liveness, IFaceVectorProtector protector, IOptions<FaceSignInSettings> settings,
    IHostEnvironment environment, IUniversityAccessContext actor, TimeProvider time, IFaceInferencePool? inferencePool = null) : IFaceSignInService
{
    private bool AllowDemo => environment.IsDevelopment() && settings.Value.AllowUnverifiedLivenessInDevelopment;
    public bool Available => settings.Value.Enabled && engine.Available && (liveness.Available || AllowDemo);
    public bool WebAvailable => settings.Value.Enabled && settings.Value.Web.Enabled && settings.Value.Web.IsValid() &&
        settings.Value.Web.Threshold.HasValue && settings.Value.Web.Margin.HasValue && inferencePool is not null &&
        inferencePool.WebEmbedding.Available && inferencePool.WebEmbedding.ModelVersion == engine.ModelVersion &&
        (inferencePool.WebLiveness.Available || AllowDemo);
    public static string HashTicket(string ticket) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ticket)));

    public Task<FaceMatchDto> MatchAsync(IReadOnlyList<byte[]> frames, string clientIp, CancellationToken ct) =>
        MatchCoreAsync(frames, clientIp, "Exam", ct);
    public Task<FaceMatchDto> MatchWebAsync(IReadOnlyList<byte[]> frames, string clientIp, CancellationToken ct) =>
        MatchCoreAsync(frames, clientIp, "Web", ct);

    private async Task<FaceMatchDto> MatchCoreAsync(IReadOnlyList<byte[]> frames, string clientIp, string purpose, CancellationToken ct)
    {
        var web = purpose == "Web";
        if (!(web ? WebAvailable : Available)) throw FaceSignInException.Unavailable();
        var inference = web ? inferencePool!.WebEmbedding : engine;
        var checker = web ? inferencePool!.WebLiveness : liveness;
        if (frames.Count is < 3 or > 5 || frames.Any(f => f.Length is < 1 or > 300 * 1024))
            throw new FaceSignInException("FACE_NOT_CLEAR", 422, "Provide 3 to 5 JPEG frames, at most 300 KB each.");
        var audit = new FaceSignInAttempt
        {
            CreatedAt = time.GetUtcNow(),
            ClientIp = clientIp.Length <= 64 ? clientIp : "unknown",
            ModelVersion = engine.ModelVersion,
            Outcome = "Rejected"
        };
        audit.Purpose = purpose;
        var vectors = new List<float[]>();
        foreach (var frame in frames)
        {
            var result = await inference.ExtractAsync(frame, true, ct);
            if (result.Vector is not null) vectors.Add(result.Vector);
        }
        if (vectors.Count == 0)
        {
            audit.Reason = "FaceNotClear"; await repository.LogAsync(audit, ct);
            throw new FaceSignInException("FACE_NOT_CLEAR", 422, "No clear face was found. Try again or use password sign-in.");
        }
        var assessment = checker is IFaceLivenessDiagnostics diagnostics
            ? await diagnostics.AssessAsync(frames, ct)
            : new FaceLivenessAssessment(await checker.CheckAsync(frames, ct), null, null);
        audit.LivenessScore = assessment.Score; audit.LivenessModelVersion = assessment.ModelVersion;
        if (assessment.Result == FaceLivenessResult.Unavailable)
        {
            audit.Reason = "LivenessUnavailable"; await repository.LogAsync(audit, ct);
            throw FaceSignInException.Unavailable();
        }
        if (assessment.Result == FaceLivenessResult.NotClear)
        {
            audit.Reason = "FaceNotClear"; await repository.LogAsync(audit, ct);
            throw new FaceSignInException("FACE_NOT_CLEAR", 422, "No clear face was found. Try again or use password sign-in.");
        }
        if (assessment.Result != FaceLivenessResult.Passed && !(AllowDemo && assessment.Result == FaceLivenessResult.NotChecked))
        {
            audit.Reason = "LivenessFailed"; return await RejectAsync(audit, ct);
        }
        var probe = FaceVectorMath.Average(vectors);
        var candidates = await repository.CandidatesAsync(time.GetUtcNow(), settings.Value.CandidateLeadMinutes,
            settings.Value.PolicyVersion, engine.ModelVersion, ct, purpose);
        audit.CandidateCount = candidates.Count;
        var scores = new List<(FaceCandidate Candidate, double Score)>();
        foreach (var candidate in candidates)
        {
            try
            {
                var vector = protector.Unprotect(candidate.UserId, candidate.PhotoRevision, candidate.ConsentRevision,
                    engine.ModelVersion, candidate.EncryptedVector);
                scores.Add((candidate, FaceVectorMath.Cosine(probe, vector)));
            }
            catch (Exception ex) when (ex is CryptographicException or System.Text.Json.JsonException or InvalidOperationException)
            {
                if (!web) throw FaceSignInException.Unavailable();
                await repository.MarkCorruptAsync(candidate, engine.ModelVersion, time.GetUtcNow(), ct);
                await repository.LogAsync(new FaceSignInAttempt
                {
                    CreatedAt = time.GetUtcNow(), Purpose = purpose, ClientIp = audit.ClientIp,
                    UserId = candidate.UserId, UniversityId = candidate.UniversityId, ModelVersion = engine.ModelVersion,
                    Outcome = "Skipped", Reason = "EmbeddingUnreadable"
                }, ct);
            }
        }
        var ranked = scores.OrderByDescending(s => s.Score).ToArray();
        audit.BestScore = ranked.Length > 0 ? ranked[0].Score : null;
        audit.SecondScore = ranked.Length > 1 ? ranked[1].Score : null;
        var threshold = web ? settings.Value.Web.Threshold!.Value : settings.Value.Threshold;
        var margin = web ? settings.Value.Web.Margin!.Value : settings.Value.Margin;
        if (ranked.Length == 0 || ranked[0].Score < threshold ||
            ranked.Length > 1 && ranked[0].Score - ranked[1].Score < margin)
        {
            audit.Reason = ranked.Length == 0 ? "NoCandidates" : "ScoreOrMargin";
            return await RejectAsync(audit, ct);
        }
        var winner = ranked[0].Candidate;
        var display = await repository.DisplayAsync(winner.UserId, winner.UniversityId, ct);
        if (display is null) { audit.Reason = "AccountChanged"; return await RejectAsync(audit, ct); }
        var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expires = time.GetUtcNow().AddSeconds(settings.Value.TicketSeconds);
        await repository.AddTicketAsync(new FaceSignInTicket
        {
            TicketHash = HashTicket(ticket),
            UserId = winner.UserId,
            UniversityId = winner.UniversityId,
            PhotoRevision = winner.PhotoRevision,
            ConsentRevision = winner.ConsentRevision,
            SecurityVersion = winner.SecurityVersion,
            ModelVersion = engine.ModelVersion,
            ExpiresAt = expires,
            Purpose = purpose
        }, ct);
        audit.UserId = winner.UserId; audit.UniversityId = winner.UniversityId;
        audit.Outcome = "Matched"; audit.Reason = "TicketIssued";
        await repository.LogAsync(audit, ct);
        return new(ticket, expires, display.Value.Name, display.Value.University, display.Value.UserCode);
    }

    private async Task<FaceMatchDto> RejectAsync(FaceSignInAttempt audit, CancellationToken ct)
    {
        await repository.LogAsync(audit, ct);
        throw new FaceSignInException("FACE_NO_MATCH", 401, "Face sign-in failed. Try again or use password sign-in.");
    }

    private (Guid User, Guid University) RequireStudent()
    {
        if (actor.Role != "Student" || actor.UserId is not Guid id || actor.UniversityId is not Guid university)
            throw new FaceSignInException("FACE_FORBIDDEN", 403, "Only students can manage their face sign-in preference.");
        return (id, university);
    }

    public async Task<FaceSignInStatusDto> GetStatusAsync(CancellationToken ct)
    {
        var (id, _) = RequireStudent();
        var consent = await repository.ConsentAsync(id, ct);
        var photo = await repository.PhotoRevisionAsync(id, ct);
        var embedding = await repository.EmbeddingAsync(id, ct);
        var enabled = consent?.Enabled != false;
        var status = photo is null ? "NoPhoto" : "Processing";
        if (enabled && embedding is not null && embedding.PhotoRevision == photo &&
            embedding.ConsentRevision == (consent?.Revision ?? Guid.Empty) && embedding.ModelVersion == engine.ModelVersion)
        {
            status = embedding.Status is "Ready" or "Unusable" ? embedding.Status : "Processing";
        }
        return new(enabled, consent?.PolicyVersion ?? settings.Value.PolicyVersion, status);
    }

    public async Task<FaceSignInStatusDto> SetConsentAsync(bool enabled, int policyVersion, CancellationToken ct)
    {
        var (id, university) = RequireStudent();
        await repository.SetConsentAsync(id, university, enabled, settings.Value.PolicyVersion, time.GetUtcNow(), ct);
        return await GetStatusAsync(ct);
    }
}
