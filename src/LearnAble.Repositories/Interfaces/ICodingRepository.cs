using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public sealed record CodingSnapshotSource(string Json, decimal? MaxScore);
public sealed record CodingRetryAuthority(Guid? PracticeOwnerId, bool ResultsReleased);

public interface ICodingRepository
{
    Task<List<CodingSubmission>> ListAsync(Guid attemptId, bool practice, Guid questionId, CancellationToken token);
    Task<List<CodingSubmission>> AttemptJobsAsync(Guid attemptId, bool practice, CancellationToken token);
    Task<Guid?> PracticeSessionIdAsync(Guid attemptId, CancellationToken token);
    Task<CodingSubmission?> FindAsync(Guid id, CancellationToken token);
    Task<CodingRetryAuthority?> RetryAuthorityAsync(CodingSubmission job, CancellationToken token);
    Task<IRepositoryTransaction?> BeginJobAsync(Guid id, CancellationToken token);
    void Add(CodingSubmission job);
    void Schedule(CodingSubmission job);
    void Audit(AuditLog entry);
    Task SaveAsync(CancellationToken token);
}

public interface ICodingWorkerRepository : ICodingRepository
{
    void AddExecution(CodingExecution execution);
    Task<CodingSubmission?> ClaimAsync(DateTimeOffset now, TimeSpan lease, CancellationToken token);
    Task<CodingSubmission?> ClaimStepAsync(Guid id, long stepVersion, DateTimeOffset now, TimeSpan lease, CancellationToken token);
    Task<List<CodingJobDispatch>> DispatchesAsync(DateTimeOffset now, CancellationToken token);
    Task MarkPublishedAsync(Guid messageId, DateTimeOffset now, CancellationToken token);
    Task<CodingSnapshotSource?> SnapshotAsync(CodingSubmission job, CancellationToken token);
}
