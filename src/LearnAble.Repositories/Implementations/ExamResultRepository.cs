using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class ExamResultRepository : GenericRepository<ExamResult>, IExamResultRepository
{
    public ExamResultRepository(LearnAbleDbContext context) : base(context) { }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid scheduleId, CancellationToken ct)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(ct);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, ct);
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_schedule WHERE exam_schedule_id = {scheduleId} FOR UPDATE", ct);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamSchedule?> GetScheduleAsync(Guid id, CancellationToken ct)
    {
        return Context.ExamSchedules.AsNoTracking().Include(e => e.Room).Include(s => s.ExamSubject).ThenInclude(e => e.Subject)
            .Include(s => s.ExamShift).SingleOrDefaultAsync(s => s.ExamScheduleId == id, ct);
    }

    public Task<ExamAttempt?> GetAttemptAsync(Guid id, CancellationToken ct)
    {
        return Context.ExamAttempts.AsNoTracking().Include(a => a.Enrollment).ThenInclude(e => e.Student).ThenInclude(s => s.AppUser)
            .Include(a => a.Enrollment).ThenInclude(e => e.ExamSchedule).ThenInclude(s => s.ExamSubject)
            .SingleOrDefaultAsync(a => a.AttemptId == id, ct);
    }

    public Task<AppUser?> GetUserAsync(Guid id, CancellationToken ct) => Context.AppUsers.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == id, ct);
    public Task<bool> HasLecturerProfileAsync(Guid id, CancellationToken ct) => Context.LecturerProfiles.AnyAsync(p => p.UserId == id, ct);

    public Task<List<Guid>> GetExpiredAttemptIdsAsync(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        return Context.ExamAttempts.AsNoTracking().Where(a => a.Enrollment.ExamScheduleId == id && a.Status == ExamAttemptStatus.Active && a.DeadlineAt <= now)
            .OrderBy(a => a.AttemptId).Select(a => a.AttemptId).ToListAsync(ct);
    }

    public async Task<GradingAttemptData?> GetDetailAsync(Guid id, CancellationToken ct)
    {
        var attempt = await GetAttemptAsync(id, ct);
        if (attempt is null)
        {
            return null;
        }
        var questions = await Context.AttemptQuestionSnapshots.AsNoTracking().Where(q => q.AttemptId == id).OrderBy(q => q.Position).ToListAsync(ct);
        var answers = await Context.AttemptAnswers.AsNoTracking().Where(a => a.AttemptId == id).ToListAsync(ct);
        return new GradingAttemptData(attempt, questions, answers, await GetResultAsync(id, ct), await GetAssignmentAsync(id, ct));
    }

    public async Task<List<GradingAttemptData>> GetSubmittedAsync(Guid scheduleId, CancellationToken ct)
    {
        var attempts = await Context.ExamAttempts.AsNoTracking().Include(a => a.Enrollment).ThenInclude(e => e.Student).ThenInclude(s => s.AppUser)
            .Include(a => a.Enrollment).ThenInclude(e => e.ExamSchedule).ThenInclude(s => s.ExamSubject)
            .Where(a => a.Enrollment.ExamScheduleId == scheduleId && a.Status == ExamAttemptStatus.Submitted).OrderBy(a => a.AttemptId).ToListAsync(ct);
        var ids = attempts.Select(a => a.AttemptId).ToArray();
        var questions = (await Context.AttemptQuestionSnapshots.AsNoTracking().Where(q => ids.Contains(q.AttemptId)).OrderBy(q => q.Position).ToListAsync(ct)).ToLookup(q => q.AttemptId);
        var answers = (await Context.AttemptAnswers.AsNoTracking().Where(a => ids.Contains(a.AttemptId)).ToListAsync(ct)).ToLookup(a => a.AttemptId);
        var results = await Context.ExamResults.Include(r => r.Questions).Where(r => ids.Contains(r.AttemptId)).ToDictionaryAsync(r => r.AttemptId, ct);
        var assignments = await Context.ExamGradingAssignments.AsNoTracking().Where(a => ids.Contains(a.AttemptId)).ToDictionaryAsync(a => a.AttemptId, ct);
        return attempts.Select(a => new GradingAttemptData(a, questions[a.AttemptId].ToList(), answers[a.AttemptId].ToList(), results.GetValueOrDefault(a.AttemptId), assignments.GetValueOrDefault(a.AttemptId))).ToList();
    }

    public Task<ExamResult?> GetResultAsync(Guid id, CancellationToken ct) => Context.ExamResults.Include(r => r.Questions).SingleOrDefaultAsync(r => r.AttemptId == id, ct);
    public Task<ExamGradingAssignment?> GetAssignmentAsync(Guid id, CancellationToken ct) => Context.ExamGradingAssignments.SingleOrDefaultAsync(a => a.AttemptId == id, ct);

    public async Task<Page<GradingAssignmentOverview>> GetAssignmentsAsync(Guid? scheduleId, Guid? lecturerId, int page, int size, CancellationToken ct)
    {
        var query = Context.ExamGradingAssignments.AsNoTracking().Include(a => a.Attempt).ThenInclude(a => a.Enrollment).ThenInclude(e => e.Student).ThenInclude(s => s.AppUser).AsQueryable();
        if (scheduleId.HasValue)
        {
            query = query.Where(a => a.Attempt.Enrollment.ExamScheduleId == scheduleId);
        }
        if (lecturerId.HasValue)
        {
            query = query.Where(a => a.LecturerId == lecturerId);
        }
        var count = await query.CountAsync(ct);
        var pageQuery = query.OrderBy(a => a.AssignedAt).ThenBy(a => a.AttemptId).Skip((page - 1) * size).Take(size);
        var items = await (from assignment in pageQuery
                           join result in Context.ExamResults.AsNoTracking() on assignment.AttemptId equals result.AttemptId into results
                           from result in results.DefaultIfEmpty()
                           select new GradingAssignmentOverview(assignment, result)).ToListAsync(ct);
        return new Page<GradingAssignmentOverview>(items, count);
    }

    public async Task<Page<ExamGradebookRow>> GetGradebookAsync(Guid id, int page, int size, CancellationToken ct)
    {
        var query = from e in Context.ExamEnrollments.AsNoTracking()
                    where e.ExamScheduleId == id && e.Status == ExamEnrollmentStatus.Registered
                    join a in Context.ExamAttempts.AsNoTracking() on e.EnrollmentId equals a.EnrollmentId into attempts
                    from a in attempts.DefaultIfEmpty()
                    join r in Context.ExamResults.AsNoTracking() on (a == null ? (Guid?)null : a.AttemptId) equals (Guid?)r.AttemptId into results
                    from r in results.DefaultIfEmpty()
                    join g in Context.ExamGradingAssignments.AsNoTracking() on (a == null ? (Guid?)null : a.AttemptId) equals (Guid?)g.AttemptId into assignments
                    from g in assignments.DefaultIfEmpty()
                    orderby e.Student.AppUser.UserCode, e.StudentId
                    select new ExamGradebookRow(e.EnrollmentId, e.StudentId, e.Student.AppUser.UserCode, e.Student.AppUser.FullName,
                        a == null ? null : a.AttemptId, a == null ? null : a.Status,
                        r == null ? null : r.AutoScore, r == null ? null : r.ManualScore, r == null ? null : r.TotalScore,
                        r == null ? null : r.MaxScore, r == null ? null : r.GradingStatus, g == null ? null : g.LecturerId, r == null ? null : r.ReviewedAt, r == null ? null : r.ReviewedBy,
                        a != null && Context.AttemptQuestionSnapshots.Any(q => q.AttemptId == a.AttemptId && q.QuestionType == QuestionType.Essay),
                        r == null ? null : r.MarkingCompletedAt, r == null ? null : r.MarkingCompletedBy);
        return new Page<ExamGradebookRow>(await query.Skip((page - 1) * size).Take(size).ToListAsync(ct), await query.CountAsync(ct));
    }

    public async Task<ExamResultReadiness> GetReadinessAsync(Guid id, CancellationToken ct)
    {
        var enrolled = Context.ExamEnrollments.Where(e => e.ExamScheduleId == id && e.Status == ExamEnrollmentStatus.Registered);
        var attempts = Context.ExamAttempts.Where(a => a.Enrollment.ExamScheduleId == id);
        var registered = await enrolled.CountAsync(ct);
        var absent = await enrolled.CountAsync(e => !Context.ExamAttempts.Any(a => a.EnrollmentId == e.EnrollmentId), ct);
        var active = await attempts.CountAsync(a => a.Status == ExamAttemptStatus.Active, ct);
        var submitted = await attempts.CountAsync(a => a.Status == ExamAttemptStatus.Submitted, ct);
        var ungraded = await attempts.CountAsync(a => a.Status == ExamAttemptStatus.Submitted && !Context.ExamResults.Any(r => r.AttemptId == a.AttemptId), ct);
        var manual = await Context.ExamResults.CountAsync(r => r.Attempt.Enrollment.ExamScheduleId == id && r.GradingStatus != ExamGradingStatus.Complete, ct);
        return new ExamResultReadiness(registered, absent, active, submitted, ungraded, manual);
    }

    public Task<ExamAttempt?> GetStudentAttemptAsync(Guid enrollmentId, CancellationToken ct) => Context.ExamAttempts.AsNoTracking().SingleOrDefaultAsync(a => a.EnrollmentId == enrollmentId, ct);
    public Task<ExamEnrollment?> GetOwnEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken ct) =>
        Context.ExamEnrollments.AsNoTracking().SingleOrDefaultAsync(e => e.ExamScheduleId == scheduleId && e.StudentId == studentId && e.Status == ExamEnrollmentStatus.Registered, ct);
    public Task<int> GetUnconfirmedMarkingCountAsync(Guid scheduleId, CancellationToken ct) =>
        Context.ExamAttempts.CountAsync(attempt => attempt.Enrollment.ExamScheduleId == scheduleId && attempt.Status == ExamAttemptStatus.Submitted &&
            Context.AttemptQuestionSnapshots.Any(question => question.AttemptId == attempt.AttemptId && question.QuestionType == QuestionType.Essay) &&
            !Context.ExamResults.Any(result => result.AttemptId == attempt.AttemptId && result.MarkingCompletedAt != null &&
                Context.ExamGradingAssignments.Any(assignment => assignment.AttemptId == attempt.AttemptId && assignment.LecturerId == result.MarkingCompletedBy)), ct);

    public Task<int> GetUnreviewedCountAsync(Guid scheduleId, CancellationToken ct) =>
        Context.ExamResults.CountAsync(r => r.Attempt.Enrollment.ExamScheduleId == scheduleId && r.ReviewedAt == null, ct);

    public void AddResult(ExamResult result) => Context.ExamResults.Add(result);
    public void AddAssignment(ExamGradingAssignment assignment) => Context.ExamGradingAssignments.Add(assignment);
    public void AddAudit(AuditLog audit) => Context.AuditLogs.Add(audit);

    public void TouchSchedule(ExamSchedule schedule)
    {
        var original = schedule.ResultsRevision;
        var target = Context.ExamSchedules.Local.FirstOrDefault(s => s.ExamScheduleId == schedule.ExamScheduleId) ?? schedule;
        if (Context.Entry(target).State == EntityState.Detached)
        {
            Context.Attach(target);
        }
        target.ResultsReleasedAt = schedule.ResultsReleasedAt;
        target.ResultsReleasedBy = schedule.ResultsReleasedBy;
        Context.Entry(target).Property(s => s.ResultsReleasedAt).IsModified = true;
        Context.Entry(target).Property(s => s.ResultsReleasedBy).IsModified = true;
        target.ResultsRevision = Guid.NewGuid();
        var property = Context.Entry(target).Property(s => s.ResultsRevision);
        property.OriginalValue = original;
        property.IsModified = true;
        schedule.ResultsRevision = target.ResultsRevision;
    }

    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);
}
