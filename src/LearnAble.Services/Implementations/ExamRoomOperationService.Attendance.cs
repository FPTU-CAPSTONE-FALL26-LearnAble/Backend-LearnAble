using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService
{
    private async Task<ExamAttendanceDto> WriteAttendanceAsync(Guid scheduleId, Func<Task<(ExamEnrollment Enrollment, StudentExamSheet Sheet)>> action, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginOperationAsync(cancellationToken);
        var(enrollment, sheet) = await action();
        await _repository.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        _changes?.Publish(scheduleId, LearnAble.BE.Services.Interfaces.ExamRoomChangeKind.AttendanceChanged);
        return MapAttendance(enrollment, sheet);
    }

    public Task<ExamAttendanceDto> CheckInAsync(
        Guid scheduleId,
        Guid enrollmentId,
        Guid lecturerId,
        CancellationToken cancellationToken
    )
    {
        return WriteAttendanceAsync(scheduleId, async () =>
        {
            var(schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(schedule.Status == ExamScheduleStatus.Published && !schedule.OpenedAt.HasValue && !schedule.ExamShift.OpenedAt.HasValue, "Check-in is locked after opening the exam.", code: "CHECK_IN_LOCKED");
            var(enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
            Require(sheet.AttendanceStatus != ExamAttendanceStatus.Absent, "Undo the absence before checking in.", code: "STUDENT_ABSENT");
            Require(sheet.AttendanceStatus != ExamAttendanceStatus.CheckedOut && !sheet.CheckedOutAt.HasValue, "Student is already checked out.");
            if (sheet.AttendanceStatus == ExamAttendanceStatus.Present && sheet.CheckedInAt.HasValue && sheet.CheckedInBy.HasValue)
            {
                return (enrollment, sheet);
            }

            var now = _time.GetUtcNow();
            Require(now >= schedule.EntryOpensAt && now < schedule.EntryClosesAt && now < schedule.ExamShift.EndsAt, "Check-in is outside the allowed entry window.");
            Require(schedule.ExamShift.Status == ExamShiftStatus.Planned && schedule.EffectiveRoom.IsActive && sheet.Seat.IsAvailable, "Room, shift or seat is unavailable.");
            Require(enrollment.Student.AppUser.Status == UserStatus.Active && enrollment.Student.AppUser.Role == UserRole.Student && enrollment.Student.EnrollmentStatus == EnrollmentStatus.Studying, "Student is inactive or not studying.");
            var before = MapAttendance(enrollment, sheet);
            sheet.AttendanceStatus = ExamAttendanceStatus.Present;
            sheet.CheckedInAt = now;
            sheet.CheckedInBy = lecturerId;
            _repository.TouchAttendance(sheet);
            var after = MapAttendance(enrollment, sheet);
            Audit(lecturerId, schedule, "CheckIn", sheet.StudentExamSheetId, before, after);
            return (enrollment, sheet);
        }, cancellationToken);
    }

    public Task<ExamAttendanceDto> UndoCheckInAsync(
        Guid scheduleId,
        Guid enrollmentId,
        Guid lecturerId,
        CancellationToken cancellationToken
    )
    {
        return WriteAttendanceAsync(scheduleId, async () =>
        {
            var(schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(schedule.Status == ExamScheduleStatus.Published && !schedule.OpenedAt.HasValue && !schedule.ExamShift.OpenedAt.HasValue, "Check-in is locked after opening the exam.", code: "CHECK_IN_LOCKED");
            Require(_time.GetUtcNow() < schedule.ExamShift.EndsAt, "The shift has ended.");
            var(enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
            Require(sheet.AttendanceStatus is ExamAttendanceStatus.Present or ExamAttendanceStatus.NotCheckedIn && !sheet.CheckedOutAt.HasValue, "Use undo absence to change an absent student.");
            if (sheet.AttendanceStatus == ExamAttendanceStatus.NotCheckedIn && !sheet.CheckedInAt.HasValue)
            {
                return (enrollment, sheet);
            }

            var attempt = await RequireAttemptStatusAsync(enrollmentId, cancellationToken);
            Require(attempt.Progress == ExamAttemptProgress.NotStarted, "Student has already started an attempt. Check-in cannot be undone.");
            var before = MapAttendance(enrollment, sheet);
            sheet.AttendanceStatus = ExamAttendanceStatus.NotCheckedIn;
            sheet.CheckedInAt = null;
            sheet.CheckedInBy = null;
            _repository.TouchAttendance(sheet);
            var after = MapAttendance(enrollment, sheet);
            Audit(lecturerId, schedule, "UndoCheckIn", sheet.StudentExamSheetId, before, after);
            return (enrollment, sheet);
        }, cancellationToken);
    }

    public Task<ExamAttendanceDto> CheckOutAsync(
        Guid scheduleId,
        Guid enrollmentId,
        Guid lecturerId,
        CancellationToken cancellationToken
    )
    {
        return WriteAttendanceAsync(scheduleId, async () =>
        {
            var(schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(schedule.Status is ExamScheduleStatus.Open or ExamScheduleStatus.Closed, "Schedule must have been opened before check-out.");
            var(enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
            if (sheet.AttendanceStatus == ExamAttendanceStatus.CheckedOut && sheet.CheckedOutAt.HasValue)
            {
                return (enrollment, sheet);
            }

            Require(sheet.AttendanceStatus == ExamAttendanceStatus.Present && sheet.CheckedInAt.HasValue && sheet.CheckedInBy.HasValue, "Student must be checked in before check-out.");
            var attempt = await RequireAttemptStatusAsync(enrollmentId, cancellationToken);
            Require(attempt.Progress is ExamAttemptProgress.Submitted or ExamAttemptProgress.Invalidated, "The attempt must be submitted or invalidated before check-out.");
            var before = MapAttendance(enrollment, sheet);
            sheet.AttendanceStatus = ExamAttendanceStatus.CheckedOut;
            sheet.CheckedOutAt = _time.GetUtcNow();
            sheet.CheckedOutBy = lecturerId;
            _repository.TouchAttendance(sheet);
            var after = MapAttendance(enrollment, sheet);
            Audit(lecturerId, schedule, "CheckOut", sheet.StudentExamSheetId, before, after);
            return (enrollment, sheet);
        }, cancellationToken);
    }
}
