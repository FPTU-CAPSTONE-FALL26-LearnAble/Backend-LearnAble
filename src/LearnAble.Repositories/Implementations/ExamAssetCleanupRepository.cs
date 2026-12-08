using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamAssetCleanupRepository(LearnAbleDbContext db) : IExamAssetCleanupRepository
{
    public Task<List<ExamAssetCleanup>> DueAsync(DateTimeOffset now, CancellationToken ct) =>
        db.ExamAssetCleanups.AsNoTracking().Where(x => x.NextAttemptAt <= now)
            .OrderBy(x => x.NextAttemptAt).Take(50).ToListAsync(ct);

    public async Task CompleteAsync(Guid id, CancellationToken ct)
    {
        var row = await db.ExamAssetCleanups.FindAsync([id], ct);
        if (row is null) return;
        db.ExamAssetCleanups.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task RetryAsync(Guid id, DateTimeOffset nextAttempt, CancellationToken ct)
    {
        var row = await db.ExamAssetCleanups.FindAsync([id], ct);
        if (row is null) return;
        row.Attempts++;
        row.NextAttemptAt = nextAttempt;
        await db.SaveChangesAsync(ct);
    }
}
