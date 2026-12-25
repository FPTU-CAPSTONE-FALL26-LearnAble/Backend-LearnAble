using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public sealed record FaceCandidate(Guid UserId, Guid UniversityId, Guid PhotoRevision, Guid ConsentRevision,
    long SecurityVersion, string EncryptedVector);
public sealed record FaceEmbeddingWork(Guid UserId, Guid UniversityId, Guid PhotoRevision, Guid ConsentRevision,
    string Bucket, string ObjectKey);

public interface IFaceSignInRepository
{
    Task<IReadOnlyList<FaceCandidate>> CandidatesAsync(DateTimeOffset now, int leadMinutes, int policyVersion, string model, CancellationToken ct, string purpose = "Exam");
    Task<bool> EligibleAsync(FaceSignInTicket ticket, DateTimeOffset now, int leadMinutes, string model, CancellationToken ct);
    Task<bool> MarkCorruptAsync(FaceCandidate candidate, string model, DateTimeOffset now, CancellationToken ct);
    Task<FaceSignInConsent?> ConsentAsync(Guid userId, CancellationToken ct);
    Task<FaceEmbedding?> EmbeddingAsync(Guid userId, CancellationToken ct);
    Task<Guid?> PhotoRevisionAsync(Guid userId, CancellationToken ct);
    Task SetConsentAsync(Guid userId, Guid universityId, bool enabled, int policyVersion, DateTimeOffset now, CancellationToken ct);
    Task AddTicketAsync(FaceSignInTicket ticket, CancellationToken ct);
    Task<FaceSignInTicket?> TicketAsync(string hash, CancellationToken ct);
    Task<bool> ConsumeTicketAsync(string hash, DateTimeOffset now, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginConfirmationAsync(CancellationToken ct);
    Task<(string Name, string University, string UserCode)?> DisplayAsync(Guid userId, Guid universityId, CancellationToken ct);
    Task LogAsync(FaceSignInAttempt attempt, CancellationToken ct);
}

public interface IFaceEmbeddingRepository
{
    Task<IReadOnlyList<FaceEmbeddingWork>> PendingAsync(string model, int policyVersion, DateTimeOffset now, CancellationToken ct);
    Task<bool> StoreAsync(FaceEmbeddingWork work, string model, string? encryptedVector, DateTimeOffset now, CancellationToken ct, bool retry = false);
    Task PurgeAsync(DateTimeOffset now, int retentionDays, CancellationToken ct);
}
