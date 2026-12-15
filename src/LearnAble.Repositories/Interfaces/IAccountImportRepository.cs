using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IAccountImportRepository
{
    Task<List<Guid>> PhotoCleanupIdsAsync(DateTimeOffset now, CancellationToken ct);
    Task<AccountImportPhoto?> PhotoForCleanupAsync(Guid id, DateTimeOffset now, CancellationToken ct);
    Task<bool> ActorValidAsync(Guid userId, Guid universityId, long securityVersion, string importRole, CancellationToken token);
    Task<AccountImportReferences> ReferencesAsync(Guid universityId, CancellationToken token);
    Task<AccountImportConflicts> ConflictsAsync(string[] codes, string[] emails, CancellationToken token);
    Task<AccountImportBatch?> GetAsync(Guid id, Guid userId, Guid? universityId, CancellationToken token);
    Task<IRepositoryTransaction?> BeginAsync(Guid? batchId, CancellationToken token);
    void AddBatch(AccountImportBatch batch);
    void Enqueue(AccountImportBatch batch);
    Task<List<AccountImportDispatch>> DispatchesAsync(DateTimeOffset now, CancellationToken ct);
    Task MarkPublishedAsync(Guid messageId, int attempt, DateTimeOffset now, CancellationToken ct);
    Task RetryAsync(Guid batchId, Guid leaseId, DateTimeOffset now, CancellationToken ct);
    Task<AccountImportBatch?> ClaimBatchAsync(Guid batchId, DateTimeOffset now, CancellationToken ct);
    void AddCredentialEmail(CredentialEmail email);
    void AddUser(AppUser user, StudentProfile? student, LecturerProfile? lecturer);
    void Audit(AccountImportBatch batch, string action);
    Task SaveAsync(CancellationToken token);
    Task<AccountImportBatch?> ClaimAsync(DateTimeOffset now, CancellationToken token);
    Task RejectAsync(Guid batchId, Guid leaseId, string code, Dictionary<int, string> rowErrors, CancellationToken token);
    Task PurgeAsync(DateTimeOffset now, CancellationToken token);
    void ClearTracking();
}
