using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamIntegrityRepository : GenericRepository<ExamAttemptIntegrityReview>, IExamIntegrityRepository
{
    public ExamIntegrityRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid scheduleId, Guid attemptId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Same order as grading/release, then the answer/submission row lock for cancellation.
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_schedule WHERE exam_schedule_id = {scheduleId} FOR UPDATE", cancellationToken);
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_attempt WHERE attempt_id = {attemptId} FOR UPDATE", cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, bool tracked, CancellationToken cancellationToken)
    {
        var query = Context.ExamAttempts.Include(attempt => attempt.IntegrityReview)
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .AsQueryable();
        if (!tracked)
        {
            query = query.AsNoTracking();
        }
        return query.SingleOrDefaultAsync(attempt => attempt.AttemptId == attemptId, cancellationToken);
    }

    public Task<ExamSchedule?> GetScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AsNoTracking().Include(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .SingleOrDefaultAsync(schedule => schedule.ExamScheduleId == scheduleId, cancellationToken);
    }

    public Task<bool> IsAssignedAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.AnyAsync(assignment => assignment.ExamScheduleId == scheduleId && assignment.LecturerId == lecturerId &&
            assignment.Status == InvigilatorAssignmentStatus.Assigned && assignment.Lecturer.AppUser.Status == UserStatus.Active, cancellationToken);
    }

    public Task<bool> HasResultAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ExamResults.AnyAsync(result => result.AttemptId == attemptId, cancellationToken);
    }

    public Task<ExamAttemptIntegrityEvent?> GetOperationAsync(Guid attemptId, Guid operationId, CancellationToken cancellationToken)
    {
        return Context.ExamAttemptIntegrityEvents.AsNoTracking().SingleOrDefaultAsync(entry => entry.AttemptId == attemptId && entry.OperationId == operationId, cancellationToken);
    }

    public async Task<Page<ExamAttemptIntegrityEvent>> GetEventsAsync(Guid attemptId, int page, int size, CancellationToken cancellationToken)
    {
        var query = Context.ExamAttemptIntegrityEvents.AsNoTracking().Where(entry => entry.AttemptId == attemptId);
        return new(await query.Include(entry => entry.Actor).OrderBy(entry => entry.CreatedAt).ThenBy(entry => entry.EventId).Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken), await query.CountAsync(cancellationToken));
    }

    public Task<int> CountEventsAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ExamAttemptIntegrityEvents.CountAsync(entry => entry.AttemptId == attemptId, cancellationToken);
    }

    public async Task<Page<ExamAttemptIntegrityReview>> ListAsync(Guid scheduleId, ExamIntegrityStatus? status, int page, int size, CancellationToken cancellationToken)
    {
        var query = Context.ExamAttemptIntegrityReviews.AsNoTracking().Include(review => review.Attempt).ThenInclude(attempt => attempt.Enrollment)
            .ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Where(review => review.Attempt.Enrollment.ExamScheduleId == scheduleId);
        if (status.HasValue)
        {
            query = query.Where(review => review.Status == status);
        }
        return new(await query.OrderByDescending(review => review.UpdatedAt).ThenBy(review => review.AttemptId)
            .Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken), await query.CountAsync(cancellationToken));
    }

    public void AddReview(ExamAttemptIntegrityReview review)
    {
        Context.ExamAttemptIntegrityReviews.Add(review);
    }

    public void AddEvent(ExamAttemptIntegrityEvent entry)
    {
        Context.ExamAttemptIntegrityEvents.Add(entry);
    }

    public void AddAudit(AuditLog audit)
    {
        Context.AuditLogs.Add(audit);
    }
}
