using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public sealed partial class ExamResultRepository : GenericRepository<ExamResult>, IExamResultRepository
{
    public ExamResultRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }

        var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_schedule WHERE exam_schedule_id = {scheduleId} FOR UPDATE", cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamSchedule?> GetScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AsNoTracking().Include(e => e.Room).Include(s => s.ExamSubject).ThenInclude(e => e.Subject).Include(s => s.ExamShift).SingleOrDefaultAsync(s => s.ExamScheduleId == id, cancellationToken);
    }

    public Task<bool> HasUnclosedShiftSchedulesAsync(Guid shiftId, CancellationToken ct) =>
        Context.ExamSchedules.AsNoTracking().AnyAsync(schedule => schedule.ExamShiftId == shiftId &&
            schedule.Status != ExamScheduleStatus.Cancelled &&
            (schedule.Status != ExamScheduleStatus.Closed || !schedule.ClosedAt.HasValue), ct);

    public Task<ExamAttempt?> GetAttemptAsync(Guid id, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AsNoTracking().Include(a => a.IntegrityReview).Include(a => a.Enrollment).ThenInclude(e => e.Student).ThenInclude(s => s.AppUser).Include(a => a.Enrollment).ThenInclude(e => e.ExamSchedule).ThenInclude(s => s.ExamSubject).SingleOrDefaultAsync(a => a.AttemptId == id, cancellationToken);
    }

    public Task<AppUser?> GetUserAsync(Guid id, CancellationToken cancellationToken) => Context.AppUsers.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == id, cancellationToken);
    public Task<bool> HasLecturerProfileAsync(Guid id, CancellationToken cancellationToken) => Context.LecturerProfiles.AnyAsync(p => p.UserId == id, cancellationToken);
    public Task<List<Guid>> GetExpiredAttemptIdsAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AsNoTracking().Where(a => a.Enrollment.ExamScheduleId == id && a.Status == ExamAttemptStatus.Active && a.DeadlineAt <= now).OrderBy(a => a.AttemptId).Select(a => a.AttemptId).ToListAsync(cancellationToken);
    }

    public async Task<GradingAttemptData?> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var attempt = await GetAttemptAsync(id, cancellationToken);
        if (attempt is null)
        {
            return null;
        }

        var questions = await Context.AttemptQuestionSnapshots.AsNoTracking().Where(q => q.AttemptId == id).OrderBy(q => q.Position).ToListAsync(cancellationToken);
        var answers = await Context.AttemptAnswers.AsNoTracking().Where(a => a.AttemptId == id).ToListAsync(cancellationToken);
        return new GradingAttemptData(attempt, questions, answers, await GetResultAsync(id, cancellationToken), await GetAssignmentAsync(id, cancellationToken));
    }

    public async Task<List<GradingAttemptData>> GetSubmittedAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var attempts = await Context.ExamAttempts.AsNoTracking().Include(a => a.IntegrityReview).Include(a => a.Enrollment).ThenInclude(e => e.Student).ThenInclude(s => s.AppUser).Include(a => a.Enrollment).ThenInclude(e => e.ExamSchedule).ThenInclude(s => s.ExamSubject).Where(a => a.Enrollment.ExamScheduleId == scheduleId && a.Status == ExamAttemptStatus.Submitted && (a.IntegrityReview == null || a.IntegrityReview.Status != ExamIntegrityStatus.Invalidated)).OrderBy(a => a.AttemptId).ToListAsync(cancellationToken);
        var ids = attempts.Select(a => a.AttemptId).ToArray();
        var questions = (await Context.AttemptQuestionSnapshots.AsNoTracking().Where(q => ids.Contains(q.AttemptId)).OrderBy(q => q.Position).ToListAsync(cancellationToken)).ToLookup(q => q.AttemptId);
        var answers = (await Context.AttemptAnswers.AsNoTracking().Where(a => ids.Contains(a.AttemptId)).ToListAsync(cancellationToken)).ToLookup(a => a.AttemptId);
        var results = await Context.ExamResults.Include(r => r.Questions).Where(r => ids.Contains(r.AttemptId)).ToDictionaryAsync(r => r.AttemptId, cancellationToken);
        var assignments = await Context.ExamGradingAssignments.AsNoTracking().Where(a => ids.Contains(a.AttemptId)).ToDictionaryAsync(a => a.AttemptId, cancellationToken);
        return attempts.Select(a => new GradingAttemptData(a, questions[a.AttemptId].ToList(), answers[a.AttemptId].ToList(), results.GetValueOrDefault(a.AttemptId), assignments.GetValueOrDefault(a.AttemptId))).ToList();
    }

    public Task<ExamResult?> GetResultAsync(Guid id, CancellationToken cancellationToken) => Context.ExamResults.Include(r => r.Questions).SingleOrDefaultAsync(r => r.AttemptId == id, cancellationToken);
    public Task<ExamGradingAssignment?> GetAssignmentAsync(Guid id, CancellationToken cancellationToken) => Context.ExamGradingAssignments.SingleOrDefaultAsync(a => a.AttemptId == id, cancellationToken);
    public async Task<Page<GradingAssignmentOverview>> GetAssignmentsAsync(
        Guid? scheduleId,
        Guid? lecturerId,
        int page,
        int size,
        CancellationToken cancellationToken
    )
    {
        var query = Context.ExamGradingAssignments.AsNoTracking()
            .Where(assignment => assignment.Attempt.IntegrityReview == null || assignment.Attempt.IntegrityReview.Status == ExamIntegrityStatus.Dismissed)
            .Include(a => a.Attempt).ThenInclude(a => a.Enrollment).ThenInclude(e => e.Student).ThenInclude(s => s.AppUser).AsQueryable();
        if (scheduleId.HasValue)
        {
            query = query.Where(a => a.Attempt.Enrollment.ExamScheduleId == scheduleId);
        }

        if (lecturerId.HasValue)
        {
            query = query.Where(a => a.LecturerId == lecturerId);
        }

        var count = await query.CountAsync(cancellationToken);
        var pageQuery = query.OrderBy(a => a.AssignedAt).ThenBy(a => a.AttemptId).Skip((page - 1) * size).Take(size);
        var items = await (
            from assignment in pageQuery
            join result in Context.ExamResults.AsNoTracking()on assignment.AttemptId equals result.AttemptId into results
            from result in results.DefaultIfEmpty()select new GradingAssignmentOverview(assignment, result)).ToListAsync(cancellationToken);
        return new Page<GradingAssignmentOverview>(items, count);
    }

    public async Task<Page<ExamGradebookRow>> GetGradebookAsync(
        Guid id,
        int page,
        int size,
        CancellationToken cancellationToken
    )
    {
        var query =
            from e in Context.ExamEnrollments.AsNoTracking()
            where e.ExamScheduleId == id && e.Status == ExamEnrollmentStatus.Registered
            join a in Context.ExamAttempts.AsNoTracking()on e.EnrollmentId equals a.EnrollmentId into attempts
            from a in attempts.DefaultIfEmpty()join r in Context.ExamResults.AsNoTracking()on (a == null ? (Guid? )null : a.AttemptId)equals (Guid? )r.AttemptId into results
            from r in results.DefaultIfEmpty()join g in Context.ExamGradingAssignments.AsNoTracking()on (a == null ? (Guid? )null : a.AttemptId)equals (Guid? )g.AttemptId into assignments
            from g in assignments.DefaultIfEmpty()
            join attendance in Context.StudentExamSheets.AsNoTracking() on e.EnrollmentId equals attendance.EnrollmentId into attendanceSheets
            from attendance in attendanceSheets.DefaultIfEmpty()
            orderby e.Student.AppUser.UserCode, e.StudentId
            select new ExamGradebookRow(
                e.EnrollmentId,
                e.StudentId,
                e.Student.AppUser.UserCode,
                e.Student.AppUser.FullName,
                a == null ? null : a.AttemptId,
                a == null ? null : a.Status,
                r == null ? null : r.AutoScore,
                r == null ? null : r.ManualScore,
                r == null ? null : r.TotalScore,
                r == null ? null : r.MaxScore,
                r == null ? null : r.GradingStatus,
                g == null ? null : g.LecturerId,
                r == null ? null : r.ReviewedAt,
                r == null ? null : r.ReviewedBy,
                a != null && Context.AttemptQuestionSnapshots.Any(q => q.AttemptId == a.AttemptId && q.QuestionType == QuestionType.Essay),
                r == null ? null : r.MarkingCompletedAt,
                r == null ? null : r.MarkingCompletedBy,
                attendance == null ? null : attendance.AttendanceStatus,
                a == null || a.IntegrityReview == null ? null : a.IntegrityReview.Status
            );
        return new Page<ExamGradebookRow>(await query.Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken), await query.CountAsync(cancellationToken));
    }

    public async Task<ExamResultReadiness> GetReadinessAsync(Guid id, CancellationToken cancellationToken)
    {
        var enrolled = Context.ExamEnrollments.Where(e => e.ExamScheduleId == id && e.Status == ExamEnrollmentStatus.Registered);
        var attempts = Context.ExamAttempts.Where(a => a.Enrollment.ExamScheduleId == id && (a.IntegrityReview == null || a.IntegrityReview.Status != ExamIntegrityStatus.Invalidated));
        var registered = await enrolled.CountAsync(cancellationToken);
        var attendancePolicyVersion = await Context.ExamSchedules.Where(schedule => schedule.ExamScheduleId == id)
            .Select(schedule => schedule.AttendancePolicyVersion).SingleAsync(cancellationToken);
        var absent = attendancePolicyVersion == 1
            ? await enrolled.CountAsync(enrollment => Context.StudentExamSheets.Any(sheet =>
                sheet.EnrollmentId == enrollment.EnrollmentId && sheet.AttendanceStatus == ExamAttendanceStatus.Absent), cancellationToken)
            : await enrolled.CountAsync(enrollment => !Context.ExamAttempts.Any(attempt => attempt.EnrollmentId == enrollment.EnrollmentId), cancellationToken);
        var attendancePending = attendancePolicyVersion == 1
            ? await enrolled.CountAsync(enrollment => !Context.StudentExamSheets.Any(sheet =>
                sheet.EnrollmentId == enrollment.EnrollmentId && sheet.AttendanceStatus != ExamAttendanceStatus.NotCheckedIn), cancellationToken)
            : 0;
        var active = await attempts.CountAsync(a => a.Status == ExamAttemptStatus.Active, cancellationToken);
        var submitted = await attempts.CountAsync(a => a.Status == ExamAttemptStatus.Submitted, cancellationToken);
        var ungraded = await attempts.CountAsync(a => a.Status == ExamAttemptStatus.Submitted && !Context.ExamResults.Any(r => r.AttemptId == a.AttemptId), cancellationToken);
        var manual = await Context.ExamResults.CountAsync(r => r.Attempt.Enrollment.ExamScheduleId == id && (r.Attempt.IntegrityReview == null || r.Attempt.IntegrityReview.Status != ExamIntegrityStatus.Invalidated) && r.GradingStatus != ExamGradingStatus.Complete, cancellationToken);
        var pendingIntegrity = await Context.ExamAttemptIntegrityReviews.CountAsync(review => review.Attempt.Enrollment.ExamScheduleId == id && review.Status == ExamIntegrityStatus.PendingReview, cancellationToken);
        var invalidated = await Context.ExamAttemptIntegrityReviews.CountAsync(review => review.Attempt.Enrollment.ExamScheduleId == id && review.Status == ExamIntegrityStatus.Invalidated, cancellationToken);
        return new ExamResultReadiness(registered, absent, active, submitted, ungraded, manual, attendancePending, pendingIntegrity, invalidated);
    }

    public Task<StudentExamSheet?> GetAttendanceAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.AsNoTracking().SingleOrDefaultAsync(sheet => sheet.EnrollmentId == enrollmentId, cancellationToken);
    }

    public Task<ExamAttempt?> GetStudentAttemptAsync(Guid enrollmentId, CancellationToken cancellationToken) => Context.ExamAttempts.AsNoTracking().Include(a => a.IntegrityReview).SingleOrDefaultAsync(a => a.EnrollmentId == enrollmentId, cancellationToken);
    public Task<ExamEnrollment?> GetOwnEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken) => Context.ExamEnrollments.AsNoTracking().SingleOrDefaultAsync(e => e.ExamScheduleId == scheduleId && e.StudentId == studentId && e.Status == ExamEnrollmentStatus.Registered, cancellationToken);
    public Task<int> GetUnconfirmedMarkingCountAsync(Guid scheduleId, CancellationToken cancellationToken) => Context.ExamAttempts.CountAsync(attempt => attempt.Enrollment.ExamScheduleId == scheduleId && attempt.Status == ExamAttemptStatus.Submitted && (attempt.IntegrityReview == null || attempt.IntegrityReview.Status != ExamIntegrityStatus.Invalidated) && Context.AttemptQuestionSnapshots.Any(question => question.AttemptId == attempt.AttemptId && question.QuestionType == QuestionType.Essay) && !Context.ExamResults.Any(result => result.AttemptId == attempt.AttemptId && result.MarkingCompletedAt != null && Context.ExamGradingAssignments.Any(assignment => assignment.AttemptId == attempt.AttemptId && assignment.LecturerId == result.MarkingCompletedBy)), cancellationToken);
    public Task<int> GetUnreviewedCountAsync(Guid scheduleId, CancellationToken cancellationToken) => Context.ExamResults.CountAsync(r => r.Attempt.Enrollment.ExamScheduleId == scheduleId && (r.Attempt.IntegrityReview == null || r.Attempt.IntegrityReview.Status != ExamIntegrityStatus.Invalidated) && r.ReviewedAt == null, cancellationToken);
    public Task<int> GetPendingIntegrityCountAsync(Guid scheduleId, CancellationToken ct)
    {
        return Context.ExamAttemptIntegrityReviews.CountAsync(review => review.Attempt.Enrollment.ExamScheduleId == scheduleId && review.Status == ExamIntegrityStatus.PendingReview, ct);
    }

    public void AddResult(ExamResult result) => Context.ExamResults.Add(result);
    public void AddAssignment(ExamGradingAssignment assignment) => Context.ExamGradingAssignments.Add(assignment);
    public void AddAudit(AuditLog audit) => Context.AuditLogs.Add(audit);
    public void TouchSchedule(ExamSchedule schedule)
    {
        var original = schedule.ResultsRevision;
        // Attach scalar keys without the no-tracking schedule's separate entity graph.
        var target = Context.ExamSchedules.Local.FirstOrDefault(s => s.ExamScheduleId == schedule.ExamScheduleId)
            ?? new ExamSchedule
            {
                ExamScheduleId = schedule.ExamScheduleId,
                ExamSubjectId = schedule.ExamSubjectId,
                ExamShiftId = schedule.ExamShiftId,
                RoomId = schedule.RoomId,
                InvigilationSlotId = schedule.InvigilationSlotId,
                ExamPaperId = schedule.ExamPaperId,
                OpenedBy = schedule.OpenedBy
            };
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

    public async Task SaveAsync(CancellationToken cancellationToken) => await SaveChangesAsync(cancellationToken);
}
