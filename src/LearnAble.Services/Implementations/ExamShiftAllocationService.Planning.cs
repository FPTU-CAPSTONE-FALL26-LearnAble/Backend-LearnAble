using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamShiftAllocationService
{
    private async Task<ExamShiftAllocationPlanDto> BuildAsync(ExamShift shift, ExamShiftAllocationRequest request, CancellationToken cancellationToken)
    {
        RequireEditable(shift);
        var selections = await _shifts.GetPaperSelectionsAsync(shift.ExamShiftId, cancellationToken);
        var selection = selections.SingleOrDefault(item => item.ReleasedAt is null);
        if (selection is null || selection.ConsumedAt.HasValue || selection.PaperVersion.Status != PaperVersionStatus.Reserved)
        {
            throw new ExamShiftAllocationException("PAPER_SELECTION_REQUIRED", "Reserve a paper version before allocating people.");
        }
        var schedules = await _shifts.GetSchedulesAsync(shift.ExamShiftId, cancellationToken);
        if (schedules.Count == 0 || schedules.Any(schedule => schedule.Status != ExamScheduleStatus.Draft || schedule.ExamSubjectId != shift.SharedExamSubjectId))
        {
            throw new ExamShiftAllocationException("INVALID_SHIFT_ROOMS", "Every shared shift room must be a Draft of the selected exam.");
        }
        foreach (var schedule in schedules)
        {
            if ((await _scheduling.GetEnrollmentsAsync(schedule.ExamScheduleId, cancellationToken)).Count > 0 ||
                (await _scheduling.GetInvigilatorsAsync(schedule.ExamScheduleId, cancellationToken)).Count > 0 ||
                (await _scheduling.GetSheetsAsync(schedule.ExamScheduleId, cancellationToken)).Count > 0)
            {
                throw new ExamShiftAllocationException("ALLOCATION_EXISTS", "This shift already has assignments. Existing allocations are never overwritten.");
            }
        }
        var exam = await _scheduling.GetExamSubjectAsync(shift.SharedExamSubjectId!.Value, cancellationToken)
            ?? throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Exam not found in this university.");
        var roomIds = schedules.Select(schedule => schedule.EffectiveRoomId).Order().ToList();
        var resources = await _resources.GetResourcesAsync(roomIds, request.Students.Select(student => student.StudentId).ToList(),
            request.LecturerIds, shift.StartsAt, shift.EndsAt, cancellationToken, shift.ExamShiftId);
        if (resources.Rooms.Count != roomIds.Count || resources.Students.Count != request.Students.Count || resources.Lecturers.Count != request.LecturerIds.Count)
        {
            throw new ExamSchedulingException(ExamSchedulingError.NotFound, "A selected resource was not found in this university.");
        }
        var issues = new List<BulkScheduleIssueDto>();
        if (!exam.RequiresSealing || exam.Status != ExamSubjectStatus.Ready)
        {
            issues.Add(new("EXAM_NOT_READY", "ExamSubject", exam.ExamSubjectId, null, "A ready sealed exam is required."));
        }
        issues.AddRange(resources.OverlappingShifts.Select(conflict => new BulkScheduleIssueDto("ROOM_OVERLAP", "Room", conflict.ExamRoomId, null, "The room has another overlapping shift.")));
        issues.AddRange(resources.StudentReservations.Select(conflict => new BulkScheduleIssueDto("STUDENT_OVERLAP", "Student", conflict.StudentId, conflict.ExamScheduleId, "The student has an overlapping schedule.")));
        issues.AddRange(resources.LecturerReservations.Select(conflict => new BulkScheduleIssueDto("LECTURER_OVERLAP", "Lecturer", conflict.LecturerId, conflict.ExamScheduleId, "The lecturer has an overlapping assignment.")));
        var entryOpensAt = schedules[0].EntryOpensAt;
        var entryClosesAt = schedules[0].EntryClosesAt;
        if (schedules.Any(schedule => schedule.EntryOpensAt != entryOpensAt || schedule.EntryClosesAt != entryClosesAt) ||
            !ExamScheduleTimeRules.EntryWindowFits(shift.StartsAt, shift.EndsAt, entryOpensAt, entryClosesAt))
        {
            issues.Add(new("INVALID_ENTRY_WINDOW", "ExamShift", shift.ExamShiftId, null, "Shared shift rooms must have the same valid entry window."));
        }
        var bulkRequest = new BulkExamScheduleRequest(request.RequestId, exam.ExamSubjectId, shift.Name, shift.StartsAt, shift.EndsAt,
            entryOpensAt, entryClosesAt, roomIds, request.Students, request.LecturerIds, request.InvigilatorsPerRoom);
        var input = new BulkAllocationInputDto(exam.Name, exam.Status == ExamSubjectStatus.Archived, exam.DurationMinutes,
            exam.Semester.StartDate, exam.Semester.EndDate, ExamCameraPolicy.RequiresCameraSeat(exam.CameraRequired, exam.CameraUnavailablePolicy),
            resources.Rooms.OrderBy(room => room.ExamRoomId).Select(room => new BulkScheduleRoomInputDto(room.ExamRoomId, room.RoomCode, room.Name, room.IsActive,
                resources.Seats.Where(seat => seat.ExamRoomId == room.ExamRoomId).OrderBy(seat => seat.SeatId).Select(seat => new BulkScheduleSeatDto(
                    seat.SeatId, seat.SeatCode, seat.RowNumber, seat.ColumnNumber, seat.IsAvailable, seat.HasComputer, seat.HasCamera)).ToList())).ToList(),
            resources.Students.OrderBy(student => student.UserId).Select(student => new BulkSchedulePersonDto(student.UserId, student.AppUser.FullName,
                student.AppUser.Status == UserStatus.Active && student.AppUser.Role == UserRole.Student && student.EnrollmentStatus == EnrollmentStatus.Studying)).ToList(),
            resources.Lecturers.OrderBy(lecturer => lecturer.UserId).Select(lecturer => new BulkSchedulePersonDto(lecturer.UserId, lecturer.AppUser.FullName,
                lecturer.AppUser.Status == UserStatus.Active && lecturer.AppUser.Role == UserRole.Lecturer)).ToList(),
            issues.OrderBy(issue => issue.Code, StringComparer.Ordinal).ThenBy(issue => issue.ResourceId).ThenBy(issue => issue.ConflictingScheduleId).ToList());
        var allocation = _planner.Build(bulkRequest, input, useAllRooms: true);
        var fingerprints = new List<string>();
        if (allocation.IsValid)
        {
            foreach (var room in allocation.Rooms)
            {
                var schedule = schedules.Single(item => item.EffectiveRoomId == room.RoomId);
                if (schedule.InvigilationSlotId is Guid slotId)
                {
                    var check = await _availability.CheckAsync(slotId, exam.ExamSubjectId, shift.StartsAt, shift.EndsAt,
                        room.Invigilators.Select(person => person.LecturerId).ToList(), schedule.ExamScheduleId, cancellationToken);
                    issues.AddRange(check.Issues);
                    fingerprints.Add(check.Fingerprint);
                }
            }
        }
        else
        {
            issues = allocation.Issues;
        }
        var roomPlans = allocation.Rooms.Select(room => new ExamShiftRoomAllocationDto(
            schedules.Single(schedule => schedule.EffectiveRoomId == room.RoomId).ExamScheduleId, room)).ToList();
        var valid = allocation.IsValid && issues.Count == 0;
        var planHash = valid ? Hash(new
        {
            shiftId = shift.ExamShiftId,
            shift.Revision,
            selection.PaperVersionId,
            selection.SelectionId,
            request = bulkRequest,
            input,
            exam.CameraRequired,
            exam.CameraUnavailablePolicy,
            schedules = schedules.Select(schedule => new { schedule.ExamScheduleId, schedule.InvigilationSlotId }).OrderBy(schedule => schedule.ExamScheduleId),
            fingerprints,
            rooms = roomPlans
        }) : null;
        return new ExamShiftAllocationPlanDto(shift.ExamShiftId, request.RequestId, shift.Revision, valid, planHash,
            roomPlans, allocation.UnusedLecturerIds, issues);
    }
}
