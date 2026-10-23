using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
internal static class ExamSchedulingWriteLock
{
    public static Task AcquireAsync(LearnAbleDbContext context, CancellationToken cancellationToken)
    {
        // A transaction-scoped table lock also coordinates exam authoring changes.
        // Acquire before reading resources; no process-local locks or added schema fields.
        return context.Database.IsNpgsql() ? context.Database.ExecuteSqlRawAsync("LOCK TABLE exam_schedule IN SHARE ROW EXCLUSIVE MODE", cancellationToken) : Task.CompletedTask;
    }
}
