using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private readonly Dictionary<Guid, Guid> _releaseScheduleByAttempt = new();
    private readonly Dictionary<Guid, bool> _releasedScheduleCache = new();

    private async Task<Guid> ResultScheduleAsync(Guid attemptId, CancellationToken ct)
    {
        if (_releaseScheduleByAttempt.TryGetValue(attemptId, out var cached))
        {
            return cached;
        }
        var tracked = ChangeTracker.Entries<ExamAttempt>().FirstOrDefault(e => e.Entity.AttemptId == attemptId)?.Entity;
        var scheduleId = tracked is null
            ? await ExamAttempts.IgnoreQueryFilters().Where(a => a.AttemptId == attemptId).Select(a => a.Enrollment.ExamScheduleId).SingleOrDefaultAsync(ct)
            : await ExamEnrollments.IgnoreQueryFilters().Where(e => e.EnrollmentId == tracked.EnrollmentId).Select(e => e.ExamScheduleId).SingleOrDefaultAsync(ct);
        _releaseScheduleByAttempt[attemptId] = scheduleId;
        return scheduleId;
    }

    private async Task<bool> IsReleasedResourceAsync(object resource, CancellationToken ct)
    {
        Guid scheduleId;
        switch (resource)
        {
            case ExamSchedule schedule:
                scheduleId = schedule.ExamScheduleId;
                break;
            case StudentExamSheet attendanceSheet:
                scheduleId = await ExamEnrollments.IgnoreQueryFilters().Where(enrollment => enrollment.EnrollmentId == attendanceSheet.EnrollmentId)
                    .Select(enrollment => enrollment.ExamScheduleId).SingleOrDefaultAsync(ct);
                break;
            case ExamAttendanceEvent attendanceEvent:
                scheduleId = await ExamEnrollments.IgnoreQueryFilters().Where(enrollment => enrollment.EnrollmentId == attendanceEvent.EnrollmentId)
                    .Select(enrollment => enrollment.ExamScheduleId).SingleOrDefaultAsync(ct);
                break;
            case ExamEnrollment enrollment:
                scheduleId = enrollment.ExamScheduleId;
                break;
            case ExamAttempt attempt:
                scheduleId = await ExamEnrollments.IgnoreQueryFilters().Where(e => e.EnrollmentId == attempt.EnrollmentId).Select(e => e.ExamScheduleId).SingleOrDefaultAsync(ct);
                break;
            case ExamAttemptIntegrityReview integrityReview:
                scheduleId = await ResultScheduleAsync(integrityReview.AttemptId, ct);
                break;
            case ExamAttemptIntegrityEvent integrityEvent:
                scheduleId = await ResultScheduleAsync(integrityEvent.AttemptId, ct);
                break;
            case ExamResult result:
                scheduleId = await ResultScheduleAsync(result.AttemptId, ct);
                break;
            case ExamQuestionResult question:
                scheduleId = await ResultScheduleAsync(question.AttemptId, ct);
                break;
            case ExamGradingAssignment assignment:
                scheduleId = await ResultScheduleAsync(assignment.AttemptId, ct);
                break;
            case AttemptAnswer answer:
                scheduleId = await ResultScheduleAsync(answer.AttemptId, ct);
                break;
            case AttemptQuestionSnapshot snapshot:
                scheduleId = await ResultScheduleAsync(snapshot.AttemptId, ct);
                break;
            case ExamShift shift:
                return await ExamSchedules.IgnoreQueryFilters().AnyAsync(s => s.ExamShiftId == shift.ExamShiftId && s.ResultsReleasedAt != null, ct);
            default:
                return false;
        }
        if (!_releasedScheduleCache.TryGetValue(scheduleId, out var released))
        {
            released = await ExamSchedules.IgnoreQueryFilters().AnyAsync(s => s.ExamScheduleId == scheduleId && s.ResultsReleasedAt != null, ct);
            _releasedScheduleCache[scheduleId] = released;
        }
        return released;
    }
}
