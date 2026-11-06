using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamTimeExtensionService
{
    private static bool Eligible(ExamAttempt attempt)
    {
        var enrollment = attempt.Enrollment;
        var schedule = enrollment.ExamSchedule;
        return attempt.Status == ExamAttemptStatus.Active && enrollment.Status == ExamEnrollmentStatus.Registered &&
            schedule.Status == ExamScheduleStatus.Open && !schedule.ResultsReleasedAt.HasValue &&
            enrollment.Student.AppUser.Status == UserStatus.Active && enrollment.Student.AppUser.Role == UserRole.Student &&
            attempt.ExtraTimeMinutes is >= 0 and <= 1440 && attempt.ExtraTimeMinutes == enrollment.ExtraTimeMinutes &&
            attempt.DurationMinutes > 0 && attempt.StartedAt.AddMinutes((long)attempt.DurationMinutes + attempt.ExtraTimeMinutes) == attempt.DeadlineAt;
    }

    private static ExamTimeExtensionStateDto State(ExamAttempt attempt, DateTimeOffset now)
    {
        var shiftEnd = attempt.ShiftEndsAt < attempt.Enrollment.ExamSchedule.ExamShift.EndsAt ? attempt.ShiftEndsAt : attempt.Enrollment.ExamSchedule.ExamShift.EndsAt;
        var limit = Math.Min(1440 - attempt.ExtraTimeMinutes, Math.Floor((shiftEnd - attempt.DeadlineAt).TotalMinutes));
        var canExtend = Eligible(attempt) && now < attempt.DeadlineAt && limit >= 1;
        return new(attempt.AttemptId, attempt.EnrollmentId, attempt.Enrollment.ExamScheduleId, attempt.Enrollment.StudentId,
            attempt.Status.ToContract(), attempt.StartedAt, attempt.DeadlineAt, shiftEnd, attempt.ExtraTimeMinutes,
            attempt.Enrollment.ExtraTimeMinutes, now, Math.Max(0, (long)Math.Ceiling((attempt.DeadlineAt - now).TotalSeconds)),
            canExtend, canExtend ? (int)limit : 0, Revision(attempt));
    }

    private static Guid Revision(ExamAttempt attempt)
    {
        // Include PostgreSQL xmin plus the timing dependencies. No new column is
        // needed; deadline/status changes also invalidate tokens in EF InMemory.
        var input = new { attempt.RowVersion, attempt.DeadlineAt, attempt.ExtraTimeMinutes, attempt.Status,
            enrollmentExtra = attempt.Enrollment.ExtraTimeMinutes, enrollmentStatus = attempt.Enrollment.Status,
            scheduleStatus = attempt.Enrollment.ExamSchedule.Status, attempt.ShiftEndsAt,
            liveShiftEnd = attempt.Enrollment.ExamSchedule.ExamShift.EndsAt, released = attempt.Enrollment.ExamSchedule.ResultsReleasedAt,
            studentStatus = attempt.Enrollment.Student.AppUser.Status };
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(input, Json))).AsSpan(0, 16));
    }
}
