using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

// Offline binding is reserved for retention, independently of the feature's current enabled flag.
public sealed class ExamActivityMaintenanceRepository : IExamActivityMaintenanceRepository
{
    private readonly LearnAbleDbContext _context;

    public ExamActivityMaintenanceRepository(DbContextOptions<LearnAbleDbContext> options)
    {
        _context = new LearnAbleDbContext(options);
    }

    public async Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ids = await _context.ExamActivitySessions.Where(session => session.ExpiresAt <= now)
            .OrderBy(session => session.ExpiresAt).Select(session => session.AttemptId).Distinct().Take(50).ToListAsync(cancellationToken);
        var deleted = 0;
        foreach (var attemptId in ids)
        {
            var repository = new ExamActivityRepository(_context);
            await using var transaction = await repository.BeginWriteAsync(attemptId, cancellationToken);
            var sessions = await _context.ExamActivitySessions.Where(session => session.AttemptId == attemptId && session.ExpiresAt <= now).ToListAsync(cancellationToken);
            var sessionIds = sessions.Select(session => session.SessionId).ToList();
            if (_context.Database.IsRelational())
            {
                await _context.ExamActivityLogs.Where(activity => sessionIds.Contains(activity.SessionId)).ExecuteDeleteAsync(cancellationToken);
                deleted += await _context.ExamActivitySessions.Where(session => sessionIds.Contains(session.SessionId)).ExecuteDeleteAsync(cancellationToken);
            }
            else
            {
                _context.ExamActivityLogs.RemoveRange(await _context.ExamActivityLogs.Where(activity => sessionIds.Contains(activity.SessionId)).ToListAsync(cancellationToken));
                _context.ExamActivitySessions.RemoveRange(sessions);
                await _context.SaveChangesAsync(cancellationToken);
                deleted += sessions.Count;
            }
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            _context.ChangeTracker.Clear();
        }
        return deleted;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
