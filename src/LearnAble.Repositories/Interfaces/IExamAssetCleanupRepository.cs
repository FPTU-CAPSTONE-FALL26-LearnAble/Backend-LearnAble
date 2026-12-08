using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamAssetCleanupRepository
{
    Task<List<ExamAssetCleanup>> DueAsync(DateTimeOffset now, CancellationToken ct);
    Task CompleteAsync(Guid id, CancellationToken ct);
    Task RetryAsync(Guid id, DateTimeOffset nextAttempt, CancellationToken ct);
}
