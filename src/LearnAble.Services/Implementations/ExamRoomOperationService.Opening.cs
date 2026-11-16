using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService
{
    public Task<ExamRoomOpenDto> OpenAsync(
        Guid scheduleId,
        Guid lecturerId,
        Guid? examPaperId,
        CancellationToken cancellationToken
    )
    {
        return WriteAsync(scheduleId, LearnAble.BE.Services.Interfaces.ExamRoomChangeKind.RoomOpened, async () =>
        {
            var(schedule, assignment) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
            Require(!schedule.ExamSubject.RequiresSealing, "Use the shared shift lifecycle for a sealed exam.", code: "SHARED_SHIFT_REQUIRED");
            Require(!schedule.ExamShift.SharedExamSubjectId.HasValue, "The Examiner must open the entire shared shift.");
            Require(assignment.AssignmentRole == InvigilatorRole.Chief, "Only the assigned Chief can open this exam room.", ExamRoomOperationError.Forbidden);
            if (schedule.Status == ExamScheduleStatus.Open)
            {
                Require(schedule.OpenedAt.HasValue && schedule.OpenedBy.HasValue, "Room opening metadata is inconsistent.");
                // Retries return the original opening; the pinned paper can never be replaced.
                Require(!examPaperId.HasValue || examPaperId == schedule.ExamPaperId, "The room was already opened with a different paper.", code: "PAPER_SELECTION_CONFLICT");
                return new ExamRoomOpenDto(scheduleId, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status), schedule.OpenedAt!.Value, schedule.OpenedBy!.Value, schedule.ExamPaperId);
            }

            Require(schedule.Status == ExamScheduleStatus.Published, "Only a Published schedule can be opened.");
            var now = _time.GetUtcNow();
            Require(now >= schedule.ExamShift.StartsAt && now >= schedule.EntryOpensAt && now < schedule.EntryClosesAt && now < schedule.ExamShift.EndsAt, "It is outside the allowed room opening window.");
            Require(schedule.ExamShift.Status == ExamShiftStatus.Planned && schedule.EffectiveRoom.IsActive, "Room or shift is unavailable.");
            Require(examPaperId.HasValue, "Select a published paper to open this exam room.", code: "PAPER_SELECTION_REQUIRED");
            var paper = await _repository.GetPaperAsync(examPaperId!.Value, cancellationToken);
            Require(paper is not null && paper.ExamSubjectId == schedule.ExamSubjectId && paper.Status == ExamPaperStatus.Published && paper.Questions.Count > 0, "The selected paper must be a published, non-empty paper of this exam.", code: "PAPER_UNAVAILABLE");
            var before = new
            {
                schedule.Status,
                schedule.OpenedAt,
                schedule.OpenedBy,
                schedule.ExamPaperId
            };
            schedule.Status = ExamScheduleStatus.Open;
            schedule.OpenedAt = now;
            schedule.OpenedBy = lecturerId;
            schedule.ExamPaperId = paper!.ExamPaperId;
            var result = new ExamRoomOpenDto(scheduleId, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status), now, lecturerId, paper.ExamPaperId);
            Audit(lecturerId, schedule, "OpenExamRoom", scheduleId, before, result);
            return result;
        }, cancellationToken);
    }
}
