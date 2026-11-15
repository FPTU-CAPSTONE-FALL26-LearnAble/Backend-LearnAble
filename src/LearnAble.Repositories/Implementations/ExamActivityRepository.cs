using System.Data;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamActivityRepository : GenericRepository<ExamActivityLog>, IExamActivityRepository
{
    public ExamActivityRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public Task<bool> IsAssignedInvigilatorAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.AnyAsync(assignment => assignment.ExamScheduleId == scheduleId &&
            assignment.LecturerId == lecturerId && assignment.Status == InvigilatorAssignmentStatus.Assigned &&
            assignment.Lecturer.AppUser.Status == UserStatus.Active, cancellationToken);
    }

    public async Task<IRepositoryTransaction?> BeginConsentAsync(CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AsNoTracking()
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .SingleOrDefaultAsync(attempt => attempt.AttemptId == attemptId, cancellationToken);
    }

    public Task<ExamEnrollment?> GetEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.Include(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .Include(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamShift)
            .SingleOrDefaultAsync(enrollment => enrollment.ExamScheduleId == scheduleId && enrollment.StudentId == studentId, cancellationToken);
    }

    public async Task<ExamAttempt?> GetAttemptByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var id = await Context.ExamAttempts.AsNoTracking().Where(attempt => attempt.EnrollmentId == enrollmentId)
            .Select(attempt => (Guid?)attempt.AttemptId).SingleOrDefaultAsync(cancellationToken);
        return id.HasValue ? await GetAttemptAsync(id.Value, cancellationToken) : null;
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            if (Context.Database.IsNpgsql())
            {
                // Serialize telemetry only; never hold the exam-attempt row lock used by submission.
                var lockKey = "exam-activity:" + attemptId.ToString("D");
                await Context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 73191))", cancellationToken);
            }
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<List<ExamActivitySession>> GetSessionsAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ExamActivitySessions.Where(session => session.AttemptId == attemptId)
            .OrderBy(session => session.ServerStartedAt).ThenBy(session => session.SessionId).ToListAsync(cancellationToken);
    }

    public Task<List<ExamActivityLog>> GetDuplicatesAsync(Guid attemptId, Guid sessionId, List<Guid> eventIds,
        List<long> sequences, CancellationToken cancellationToken)
    {
        return Context.ExamActivityLogs.AsNoTracking().Where(activity => activity.AttemptId == attemptId &&
            (eventIds.Contains(activity.ClientEventId) || (activity.SessionId == sessionId && sequences.Contains(activity.SequenceNumber))))
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ExamActivityLogs.CountAsync(activity => activity.AttemptId == attemptId, cancellationToken);
    }

    public async Task<HashSet<Guid>> GetQuestionIdsAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return (await Context.AttemptQuestionSnapshots.Where(question => question.AttemptId == attemptId)
            .Select(question => question.ExamQuestionId).ToListAsync(cancellationToken)).ToHashSet();
    }

    public async Task<(List<ExamActivityLog> Items, int TotalCount)> QueryAsync(Guid attemptId, ActivityLogFilter filter, CancellationToken cancellationToken)
    {
        var query = Context.ExamActivityLogs.AsNoTracking().Where(activity => activity.AttemptId == attemptId && activity.ReceivedAt <= filter.AsOfReceivedAt);
        if (filter.EventType.HasValue)
        {
            query = query.Where(activity => activity.EventType == filter.EventType.Value);
        }
        if (filter.SessionId.HasValue)
        {
            query = query.Where(activity => activity.SessionId == filter.SessionId.Value);
        }
        if (filter.FromOffsetMs.HasValue)
        {
            query = query.Where(activity => activity.AttemptOffsetMs >= filter.FromOffsetMs.Value);
        }
        if (filter.ToOffsetMs.HasValue)
        {
            query = query.Where(activity => activity.AttemptOffsetMs <= filter.ToOffsetMs.Value);
        }
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(activity => activity.AttemptOffsetMs == null).ThenBy(activity => activity.AttemptOffsetMs)
            .ThenBy(activity => activity.SessionId).ThenBy(activity => activity.SequenceNumber).ThenBy(activity => activity.ActivityId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(cancellationToken);
        return (items, count);
    }

    public Task<List<ActivitySequence>> GetSequencesAsync(Guid attemptId, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        return Context.ExamActivityLogs.AsNoTracking().Where(activity => activity.AttemptId == attemptId && activity.ReceivedAt <= asOf)
            .OrderBy(activity => activity.SessionId).ThenBy(activity => activity.SequenceNumber)
            .Select(activity => new ActivitySequence(activity.SessionId, activity.SequenceNumber, activity.EventType)).ToListAsync(cancellationToken);
    }

    public Task<List<ActivityVideoReference>> GetVideoReferencesAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ProctoringRecordingSegments.AsNoTracking().Where(segment => segment.Recording.AttemptId == attemptId)
            .OrderBy(segment => segment.Recording.StartedAt).ThenBy(segment => segment.SequenceNumber)
            .Select(segment => new ActivityVideoReference(segment.RecordingId, segment.SequenceNumber, segment.Recording.StartedAt,
                segment.StartedOffsetMs, segment.VerifiedDurationMs ?? segment.DurationMs, segment.Recording.ExpiresAt,
                segment.Status == ProctoringSegmentStatus.Ready && segment.Recording.Status != ProctoringRecordingStatus.Deleted,
                segment.Status == ProctoringSegmentStatus.Deleted || segment.Recording.Status == ProctoringRecordingStatus.Deleted))
            .ToListAsync(cancellationToken);
    }

    public void AddAudit(AuditLog audit)
    {
        Context.AuditLogs.Add(audit);
    }

    public void AddSession(ExamActivitySession session)
    {
        Context.ExamActivitySessions.Add(session);
    }

    public void AddEvents(IEnumerable<ExamActivityLog> events)
    {
        Context.ExamActivityLogs.AddRange(events);
    }
}
