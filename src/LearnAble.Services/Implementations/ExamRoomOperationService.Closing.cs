using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService
{
    public async Task<ExamRoomCloseDto> CloseAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        var (initialSchedule, initialAssignment) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
        Require(initialAssignment.AssignmentRole == InvigilatorRole.Chief, "Only the assigned Chief can close this exam room.", ExamRoomOperationError.Forbidden);
        if (initialSchedule.AttendancePolicyVersion == 1)
        {
            Require(_attendanceFinalizer is not null, "Attendance maintenance is unavailable.", ExamRoomOperationError.AttemptStatusUnavailable);
        }

        var closedRoom = await WriteAsync(scheduleId, LearnAble.BE.Services.Interfaces.ExamRoomChangeKind.RoomClosed, async () =>
        {
            var(schedule, assignment) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(assignment.AssignmentRole == InvigilatorRole.Chief, "Only the assigned Chief can close this exam room.", ExamRoomOperationError.Forbidden);
            if (schedule.Status == ExamScheduleStatus.Closed)
            {
                Require(schedule.ClosedAt.HasValue, "Room closing metadata is inconsistent.");
                return new ExamRoomCloseDto(scheduleId, LearnAble.BE.Services.Enums.ExamScheduleStatus.Closed, schedule.ClosedAt!.Value);
            }

            Require(schedule.Status == ExamScheduleStatus.Open && schedule.OpenedAt.HasValue && schedule.OpenedBy.HasValue, "Only an opened exam room can be closed.");
            var now = _time.GetUtcNow();
            Require(!await _repository.HasActiveAttemptsAsync(scheduleId, cancellationToken), "Finalize or submit all active attempts before closing the room.", code: "ACTIVE_ATTEMPTS_REMAIN");
            var before = new
            {
                schedule.Status,
                schedule.ClosedAt
            };
            schedule.Status = ExamScheduleStatus.Closed;
            schedule.ClosedAt = now.AddTicks(-(now.Ticks % 10));
            if (schedule.ExamShift.SharedExamSubjectId.HasValue && !await _repository.HasUnclosedSchedulesAsync(schedule.ExamShiftId, scheduleId, cancellationToken))
            {
                schedule.ExamShift.Status = ExamShiftStatus.Completed;
            }

            var result = new ExamRoomCloseDto(scheduleId, LearnAble.BE.Services.Enums.ExamScheduleStatus.Closed, schedule.ClosedAt.Value);
            Audit(lecturerId, schedule, "CloseExamRoom", scheduleId, before, result);
            return result;
        }, cancellationToken);
        // Closing commits first so a concurrent start cannot create a new attempt.
        // Both a repeated close and the maintenance worker retry attendance safely.
        if (initialSchedule.AttendancePolicyVersion == 1)
        {
            await _attendanceFinalizer!.FinalizeAsync(scheduleId, cancellationToken);
        }
        return closedRoom;
    }
}
