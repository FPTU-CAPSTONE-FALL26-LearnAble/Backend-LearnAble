using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService
{
    public Task<ExamAttendanceDto> CheckInAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var (schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(schedule.Status is ExamScheduleStatus.Published or ExamScheduleStatus.Open, "Schedule is not available for check-in.");
            var (enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
            Require(sheet.AttendanceStatus != ExamAttendanceStatus.CheckedOut && !sheet.CheckedOutAt.HasValue, "Student is already checked out.");
            if (sheet.AttendanceStatus == ExamAttendanceStatus.Present && sheet.CheckedInAt.HasValue && sheet.CheckedInBy.HasValue)
            {
                return MapAttendance(enrollment, sheet);
            }

            var now = _time.GetUtcNow();
            Require(now >= schedule.EntryOpensAt && now < schedule.EntryClosesAt && now < schedule.ExamShift.EndsAt, "Check-in is outside the allowed entry window.");
            Require(
                schedule.ExamShift.Status == ExamShiftStatus.Planned && schedule.EffectiveRoom.IsActive && sheet.Seat.IsAvailable,
                "Room, shift or seat is unavailable."
            );
            Require(
                enrollment.Student.AppUser.Status == UserStatus.Active && enrollment.Student.AppUser.Role == UserRole.Student && enrollment.Student.EnrollmentStatus == EnrollmentStatus.Studying,
                "Student is inactive or not studying."
            );
            var before = MapAttendance(enrollment, sheet);
            sheet.AttendanceStatus = ExamAttendanceStatus.Present;
            sheet.CheckedInAt = now;
            sheet.CheckedInBy = lecturerId;
            var after = MapAttendance(enrollment, sheet);
            Audit(lecturerId, schedule, "CheckIn", sheet.StudentExamSheetId, before, after);
            return after;
        },
            cancellationToken
        );
    }

    public Task<ExamAttendanceDto> UndoCheckInAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var (schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(schedule.Status is ExamScheduleStatus.Published or ExamScheduleStatus.Open, "Schedule does not allow undoing check-in.");
            var (enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
            Require(sheet.AttendanceStatus != ExamAttendanceStatus.CheckedOut && !sheet.CheckedOutAt.HasValue, "A checked-out student cannot be changed.");
            if (sheet.AttendanceStatus == ExamAttendanceStatus.NotCheckedIn && !sheet.CheckedInAt.HasValue)
            {
                return MapAttendance(enrollment, sheet);
            }

            var attempt = await RequireAttemptStatusAsync(enrollmentId, cancellationToken);
            Require(attempt.Progress == ExamAttemptProgress.NotStarted, "Student has already started an attempt. Check-in cannot be undone.");
            var before = MapAttendance(enrollment, sheet);
            sheet.AttendanceStatus = ExamAttendanceStatus.NotCheckedIn;
            sheet.CheckedInAt = null;
            sheet.CheckedInBy = null;
            var after = MapAttendance(enrollment, sheet);
            Audit(lecturerId, schedule, "UndoCheckIn", sheet.StudentExamSheetId, before, after);
            return after;
        },
            cancellationToken
        );
    }

    public Task<ExamAttendanceDto> CheckOutAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var (schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(schedule.Status is ExamScheduleStatus.Open or ExamScheduleStatus.Closed, "Schedule must have been opened before check-out.");
            var (enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
            if (sheet.AttendanceStatus == ExamAttendanceStatus.CheckedOut && sheet.CheckedOutAt.HasValue)
            {
                return MapAttendance(enrollment, sheet);
            }

            Require(
                sheet.AttendanceStatus == ExamAttendanceStatus.Present && sheet.CheckedInAt.HasValue && sheet.CheckedInBy.HasValue,
                "Student must be checked in before check-out."
            );
            var attempt = await RequireAttemptStatusAsync(enrollmentId, cancellationToken);
            Require(attempt.Progress == ExamAttemptProgress.Submitted, "Student has not submitted the exam.");
            var before = MapAttendance(enrollment, sheet);
            sheet.AttendanceStatus = ExamAttendanceStatus.CheckedOut;
            sheet.CheckedOutAt = _time.GetUtcNow();
            sheet.CheckedOutBy = lecturerId;
            var after = MapAttendance(enrollment, sheet);
            Audit(lecturerId, schedule, "CheckOut", sheet.StudentExamSheetId, before, after);
            return after;
        },
            cancellationToken
        );
    }
}
