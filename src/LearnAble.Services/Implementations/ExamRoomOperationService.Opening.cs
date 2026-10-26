using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService
{
    public Task<ExamRoomOpenDto> OpenAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var(schedule, assignment) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(assignment.AssignmentRole == InvigilatorRole.Chief, "Only the assigned Chief can open this exam room.", ExamRoomOperationError.Forbidden);
            if (schedule.Status == ExamScheduleStatus.Open)
            {
                Require(schedule.OpenedAt.HasValue && schedule.OpenedBy.HasValue, "Room opening metadata is inconsistent.");
                return new ExamRoomOpenDto(scheduleId, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status), schedule.OpenedAt!.Value, schedule.OpenedBy!.Value);
            }

            Require(schedule.Status == ExamScheduleStatus.Published, "Only a Published schedule can be opened.");
            var now = _time.GetUtcNow();
            Require(
                now >= schedule.ExamShift.StartsAt && now >= schedule.EntryOpensAt && now < schedule.EntryClosesAt && now < schedule.ExamShift.EndsAt,
                "It is outside the allowed room opening window."
            );
            Require(schedule.ExamShift.Status == ExamShiftStatus.Planned && schedule.ExamShift.ExamRoom.IsActive, "Room or shift is unavailable.");
            var before = new
            {
                schedule.Status,
                schedule.OpenedAt,
                schedule.OpenedBy
            };
            schedule.Status = ExamScheduleStatus.Open;
            schedule.OpenedAt = now;
            schedule.OpenedBy = lecturerId;
            var result = new ExamRoomOpenDto(scheduleId, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status), now, lecturerId);
            Audit(lecturerId, schedule, "OpenExamRoom", scheduleId, before, result);
            return result;
        },
            cancellationToken
        );
    }
}
