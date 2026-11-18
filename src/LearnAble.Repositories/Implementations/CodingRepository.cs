using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class CodingRepository(LearnAbleDbContext database) : ICodingRepository
{
    protected LearnAbleDbContext Database => database;

    private DbSet<CodingSubmission> Jobs => database.Set<CodingSubmission>();

    public Task<List<CodingSubmission>> ListAsync(Guid attemptId, bool practice, Guid questionId, CancellationToken token) =>
        Jobs.AsNoTracking().Where(job => job.QuestionId == questionId &&
            (practice ? job.PracticeAttemptId == attemptId : job.ExamAttemptId == attemptId))
            .OrderByDescending(job => job.Sequence).ToListAsync(token);

    public Task<List<CodingSubmission>> AttemptJobsAsync(Guid attemptId, bool practice, CancellationToken token) =>
        Jobs.AsNoTracking().Where(job => (job.IsSelected || job.Status == CodingJobStatus.InfrastructureFailed) &&
            (practice ? job.PracticeAttemptId == attemptId : job.ExamAttemptId == attemptId))
            .OrderBy(job => job.QuestionId).ThenBy(job => job.Sequence).ToListAsync(token);

    public Task<Guid?> PracticeSessionIdAsync(Guid attemptId, CancellationToken token) =>
        database.Set<PracticeAttempt>().Where(attempt => attempt.PracticeAttemptId == attemptId)
            .Select(attempt => (Guid?)attempt.Participant.PracticeSessionId).SingleOrDefaultAsync(token);

    public Task<CodingSubmission?> FindAsync(Guid id, CancellationToken token) =>
        Jobs.Include(job => job.Executions).SingleOrDefaultAsync(job => job.SubmissionId == id, token);

    public void Add(CodingSubmission job) => Jobs.Add(job);
    public void Audit(AuditLog entry) => database.Set<AuditLog>().Add(entry);
    public async Task SaveAsync(CancellationToken token) => await database.SaveChangesAsync(token);

    public async Task<CodingSubmission?> ClaimAsync(DateTimeOffset now, TimeSpan lease, CancellationToken token)
    {
        if (!database.Database.IsNpgsql())
        {
            throw new InvalidOperationException("The coding worker requires PostgreSQL leases.");
        }

        await using var transaction = await database.Database.BeginTransactionAsync(token);
        await database.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(2135028177)", token);
        var active = await Jobs
            .Where(job => job.Status == CodingJobStatus.Dispatching || job.Status == CodingJobStatus.Running)
            .OrderBy(job => job.CreatedAt).ThenBy(job => job.SubmissionId).FirstOrDefaultAsync(token);
        var next = active ?? await Jobs.Where(job => job.Status == CodingJobStatus.Pending && (job.IsRun || job.IsSelected) && job.NextRunAt <= now)
            .OrderBy(job => job.CreatedAt).ThenBy(job => job.SubmissionId).FirstOrDefaultAsync(token);
        if (next is null || next.NextRunAt > now || next.LeaseUntil > now)
        {
            return null;
        }

        await database.Entry(next).Collection(job => job.Executions).LoadAsync(token);
        if (next.Status is CodingJobStatus.Pending or CodingJobStatus.Dispatching)
        {
            next.Status = CodingJobStatus.Dispatching;
        }

        next.LeaseId = Guid.NewGuid();
        next.LeaseUntil = now + lease;
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return next;
    }

    public async Task<IRepositoryTransaction?> BeginJobAsync(Guid id, CancellationToken token)
    {
        if (!database.Database.IsNpgsql())
        {
            return null;
        }

        var transaction = await database.Database.BeginTransactionAsync(token);
        try
        {
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM coding_submission WHERE \"SubmissionId\" = {id} FOR UPDATE", token);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<CodingSnapshotSource?> SnapshotAsync(CodingSubmission job, CancellationToken token)
    {
        if (job.ExamAttemptId is { } examAttempt)
        {
            return database.Set<AttemptQuestionSnapshot>().AsNoTracking()
                .Where(row => row.AttemptId == examAttempt && row.ExamQuestionId == job.QuestionId)
                .Select(row => new CodingSnapshotSource(row.ContentSnapshot, row.MaxScore)).SingleOrDefaultAsync(token);
        }

        return database.Set<PracticeAttempt>().AsNoTracking().Where(attempt => attempt.PracticeAttemptId == job.PracticeAttemptId)
            .Select(attempt => new CodingSnapshotSource(attempt.SnapshotJson, null)).SingleOrDefaultAsync(token);
    }

    public Task<CodingRetryAuthority?> RetryAuthorityAsync(CodingSubmission job, CancellationToken token)
    {
        if (job.ExamAttemptId is { } examAttempt)
        {
            return database.Set<ExamAttempt>().AsNoTracking().Where(attempt => attempt.AttemptId == examAttempt)
                .Select(attempt => new CodingRetryAuthority(null, attempt.Enrollment.ExamSchedule.ResultsReleasedAt != null))
                .SingleOrDefaultAsync(token);
        }

        return database.Set<PracticeAttempt>().AsNoTracking().Where(attempt => attempt.PracticeAttemptId == job.PracticeAttemptId)
            .Select(attempt => new CodingRetryAuthority(
                attempt.Participant.Session.ExamPaper.ExamSubject.CreatedBy, attempt.Participant.Session.ReleasedAt != null))
            .SingleOrDefaultAsync(token);
    }
}

// Only the background processor uses an unscoped database, as with maintenance repositories.
public sealed class CodingWorkerRepository(DbContextOptions<LearnAbleDbContext> options)
    : CodingRepository(new LearnAbleDbContext(options)), ICodingWorkerRepository, IAsyncDisposable
{
    public void AddExecution(CodingExecution execution) => Database.Add(execution);

    public ValueTask DisposeAsync() => Database.DisposeAsync();
}
