using System.Data;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public sealed class ExamAttemptRepository : GenericRepository<ExamAttempt>, IExamAttemptRepository
{
    public ExamAttemptRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<IRepositoryTransaction?> BeginAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }

        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            // Lock before reading attempt state so every later read in this transaction sees the latest commit.
            if (Context.Database.IsNpgsql())
            {
                await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_attempt WHERE attempt_id = {attemptId} FOR UPDATE", cancellationToken);
            }

            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private IQueryable<ExamAttempt> Attempts => Context.ExamAttempts
        .Include(x => x.Enrollment).ThenInclude(x => x.Student).ThenInclude(x => x.AppUser)
        .Include(x => x.Enrollment).ThenInclude(x => x.ExamSchedule).ThenInclude(x => x.ExamSubject).ThenInclude(x => x.Subject);

    public Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Attempts.SingleOrDefaultAsync(x => x.AttemptId == attemptId, cancellationToken);
    }

    public Task<ExamAttempt?> GetByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        // Untracked: callers only locate the attempt here, then reload it after taking the row lock.
        return Attempts.AsNoTracking().SingleOrDefaultAsync(x => x.EnrollmentId == enrollmentId, cancellationToken);
    }

    public Task<List<ExamAttempt>> GetByEnrollmentsAsync(IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AsNoTracking().Include(attempt => attempt.IntegrityReview).Where(x => enrollmentIds.Contains(x.EnrollmentId)).ToListAsync(cancellationToken);
    }

    public Task<List<AttemptQuestionSnapshot>> GetQuestionsAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.AttemptQuestionSnapshots.AsNoTracking().Where(x => x.AttemptId == attemptId).OrderBy(x => x.Position).ToListAsync(cancellationToken);
    }

    public Task<List<AttemptAnswer>> GetAnswersAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.AttemptAnswers.Where(x => x.AttemptId == attemptId).ToListAsync(cancellationToken);
    }

    public Task<List<ExamOperation>> GetOperationsAsync(Guid attemptId, IReadOnlyCollection<Guid> operationIds, CancellationToken cancellationToken)
    {
        return Context.ExamOperations.AsNoTracking().Where(x => x.AttemptId == attemptId && operationIds.Contains(x.OperationId)).ToListAsync(cancellationToken);
    }

    public void AddAttempt(ExamAttempt attempt)
    {
        Context.ExamAttempts.Add(attempt);
    }

    public void AddAnswer(AttemptAnswer answer)
    {
        Context.AttemptAnswers.Add(answer);
    }

    public void AddOperation(ExamOperation operation)
    {
        Context.ExamOperations.Add(operation);
    }

    public void AddAudit(AuditLog audit)
    {
        Context.AuditLogs.Add(audit);
    }
}
