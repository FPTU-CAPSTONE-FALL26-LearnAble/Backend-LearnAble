using LearnAble.BE.Services.Exams;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService
{
    public async Task<PagedResult<ExamScheduleDto>> GetSchedulesAsync(ExamSchedulingQuery query, CancellationToken cancellationToken)
    {
        return MapPage(await _repository.GetSchedulesAsync(Filter(query), cancellationToken), query, MapSchedule);
    }

    public async Task<ExamScheduleDto> GetScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        return MapSchedule(Found(await _repository.GetScheduleAsync(id, cancellationToken)));
    }

    private static void RequireLegacyExam(ExamSubject exam)
    {
        if (exam.Purpose == "Practice")
            throw new ExamSchedulingException(ExamSchedulingError.Conflict, "Use Lecturer Practice sessions without rooms.", "PRACTICE_SESSION_REQUIRED");
        if (exam.RequiresSealing)
        {
            throw new ExamSchedulingException(ExamSchedulingError.Conflict,
                "Use the shared shift lifecycle for a sealed exam.", "SHARED_SHIFT_REQUIRED");
        }
    }

    private async Task<(ExamSubject Exam, ExamShift Shift)> ValidateScheduleRequestAsync(ExamScheduleRequest request, Guid? exceptId, CancellationToken cancellationToken)
    {
        var exam = Found(await _repository.GetExamSubjectAsync(request.ExamSubjectId, cancellationToken));
        RequireLegacyExam(exam);
        var shift = Found(await _repository.GetShiftAsync(request.ExamShiftId, cancellationToken));
        Require(!shift.SharedExamSubjectId.HasValue, "Use the shared shift rooms endpoint.", ExamSchedulingError.Conflict);
        Require(exam.Status != ExamSubjectStatus.Archived, "Exam is archived.", ExamSchedulingError.Conflict);
        Require(exam.Subject.UniversityId == shift.ExamRoom.UniversityId, "Exam and room must belong to the same university.");
        Require(shift.Status == ExamShiftStatus.Planned && shift.ExamRoom.IsActive, "Shift or room is unavailable.", ExamSchedulingError.Conflict);
        Require(shift.StartsAt > DateTimeOffset.UtcNow, "Schedule must start in the future.");
        Require(ExamScheduleTimeRules.EntryWindowFits(shift.StartsAt, shift.EndsAt, request.EntryOpensAt, request.EntryClosesAt), "Entry window must be within the shift and open before it closes.");
        Require(ExamScheduleTimeRules.DurationFits(shift.EndsAt, request.EntryClosesAt, exam.DurationMinutes, 0), "The shift must allow the full exam duration after entry closes.");
        // Semester boundaries are local dates in the project's deployment timezone.
        Require(ExamScheduleTimeRules.WithinSemester(shift.StartsAt, shift.EndsAt, exam.Semester.StartDate, exam.Semester.EndDate), "Shift must be within the exam semester.");
        var overlaps = await _repository.GetOverlappingSchedulesAsync(shift.StartsAt, shift.EndsAt, exceptId, cancellationToken);
        Require(!overlaps.Any(x => x.EffectiveRoomId == shift.ExamRoomId), "Room already has an overlapping exam schedule.", ExamSchedulingError.Conflict);
        return (exam, shift);
    }

    public Task<ExamScheduleDto> CreateScheduleAsync(ExamScheduleRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(async () =>
        {
            var(exam, shift) = await ValidateScheduleRequestAsync(request, null, cancellationToken);
            var schedule = new ExamSchedule
            {
                AttendancePolicyVersion = 1,
                ExamSubjectId = exam.ExamSubjectId,
                ExamSubject = exam,
                ExamShiftId = shift.ExamShiftId,
                ExamShift = shift,
                EntryOpensAt = request.EntryOpensAt.ToUniversalTime(),
                EntryClosesAt = request.EntryClosesAt.ToUniversalTime()
            };
            _repository.AddSchedule(schedule);
            return MapSchedule(schedule);
        }, cancellationToken);
    }

    public Task<ExamScheduleDto> UpdateScheduleAsync(Guid id, ExamScheduleRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(id, cancellationToken));
            EnsureDraft(schedule);
            RequireLegacyExam(schedule.ExamSubject);
            Require(!schedule.ExamShift.SharedExamSubjectId.HasValue, "Use the shared shift lifecycle to change its rooms.", ExamSchedulingError.Conflict);
            var(exam, shift) = await ValidateScheduleRequestAsync(request, id, cancellationToken);
            var enrollments = (await _repository.GetEnrollmentsAsync(id, cancellationToken)).Where(x => x.Status == ExamEnrollmentStatus.Registered).ToList();
            var invigilators = (await _repository.GetInvigilatorsAsync(id, cancellationToken)).Where(x => x.Status == InvigilatorAssignmentStatus.Assigned).ToList();
            Require(schedule.ExamSubjectId == request.ExamSubjectId || enrollments.Count == 0, "Remove enrollments before changing the exam.", ExamSchedulingError.Conflict);
            foreach (var enrollment in enrollments)
            {
                ValidateExtraTime(exam, shift, request.EntryClosesAt, enrollment.ExtraTimeMinutes);
            }

            var conflicts = await FindConflictsAsync(shift, enrollments.Select(x => x.StudentId).ToList(), invigilators.Select(x => x.LecturerId).ToList(), id, cancellationToken);
            Require(conflicts.Count == 0, "New shift conflicts with a student or invigilator schedule.", ExamSchedulingError.Conflict);
            if (schedule.InvigilationSlotId.HasValue)
            {
                var check = await _availability.CheckAsync(schedule.InvigilationSlotId.Value, exam.ExamSubjectId, shift.StartsAt, shift.EndsAt, invigilators.Select(assignment => assignment.LecturerId).ToList(), id, cancellationToken);
                Require(check.IsValid, string.Join(" ", check.Issues.Select(issue => issue.Message)), ExamSchedulingError.Conflict);
            }

            if (schedule.ExamShiftId != shift.ExamShiftId)
            {
                _repository.RemoveSheets(await _repository.GetSheetsAsync(id, cancellationToken));
            }

            schedule.ExamSubjectId = exam.ExamSubjectId;
            schedule.ExamSubject = exam;
            schedule.ExamShiftId = shift.ExamShiftId;
            schedule.ExamShift = shift;
            schedule.EntryOpensAt = request.EntryOpensAt.ToUniversalTime();
            schedule.EntryClosesAt = request.EntryClosesAt.ToUniversalTime();
            return MapSchedule(schedule);
        }, cancellationToken);
    }

    public async Task DeleteScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        await WriteAsync(async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(id, cancellationToken));
            EnsureDraft(schedule);
            Require(!schedule.ExamShift.SharedExamSubjectId.HasValue, "Use the shared shift lifecycle to change its rooms.", ExamSchedulingError.Conflict);
            _repository.RemoveSheets(await _repository.GetSheetsAsync(id, cancellationToken));
            _repository.RemoveEnrollments(await _repository.GetEnrollmentsAsync(id, cancellationToken));
            _repository.RemoveInvigilators(await _repository.GetInvigilatorsAsync(id, cancellationToken));
            _repository.RemoveSchedule(schedule);
            return true;
        }, cancellationToken);
    }

    public Task<ExamScheduleDto> PublishScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        return WriteAsync(async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(id, cancellationToken));
            if (schedule.Status is ExamScheduleStatus.Published or ExamScheduleStatus.Open or ExamScheduleStatus.Closed)
            {
                await _notifications.StagePublishedAsync(id, false, cancellationToken);
                return MapSchedule(schedule);
            }

            EnsureDraft(schedule);
            Require(!schedule.ExamShift.SharedExamSubjectId.HasValue, "Use the shared shift lifecycle to change its rooms.", ExamSchedulingError.Conflict);
            RequireLegacyExam(schedule.ExamSubject);
            var validation = await ValidateScheduleAsync(id, cancellationToken);
            Require(validation.IsValid, string.Join(" ", validation.Errors), ExamSchedulingError.Conflict);
            schedule.AttendancePolicyVersion = 1;
            schedule.Status = ExamScheduleStatus.Published;
            await _notifications.StagePublishedAsync(id, true, cancellationToken);
            return MapSchedule(schedule);
        }, cancellationToken);
    }

    public Task<ExamScheduleDto> CancelScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        return WriteAsync(async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(id, cancellationToken));
            Require(!schedule.ExamShift.SharedExamSubjectId.HasValue, "Cancel the shared shift rather than an individual room.", ExamSchedulingError.Conflict);
            Require(schedule.Status is ExamScheduleStatus.Draft or ExamScheduleStatus.Published or ExamScheduleStatus.Cancelled, "An opened or closed schedule cannot be cancelled.", ExamSchedulingError.Conflict);
            if (schedule.Status == ExamScheduleStatus.Cancelled)
            {
                return MapSchedule(schedule);
            }

            Require(schedule.ExamShift.StartsAt > DateTimeOffset.UtcNow, "A started schedule cannot be cancelled.", ExamSchedulingError.Conflict);
            foreach (var enrollment in await _repository.GetEnrollmentsAsync(id, cancellationToken))
            {
                enrollment.Status = ExamEnrollmentStatus.Cancelled;
            }

            foreach (var assignment in await _repository.GetInvigilatorsAsync(id, cancellationToken))
            {
                assignment.Status = InvigilatorAssignmentStatus.Cancelled;
            }

            // Keep exam sheets as history. Cancelled schedules do not reserve seats or people.
            schedule.Status = ExamScheduleStatus.Cancelled;
            return MapSchedule(schedule);
        }, cancellationToken);
    }

    public async Task<PagedResult<MyExamScheduleDto>> GetMySchedulesAsync(
        Guid userId,
        LearnAble.BE.Services.Enums.UserRole role,
        ExamSchedulingQuery query,
        CancellationToken cancellationToken
    )
    {
        var filter = Filter(query)with
        {
            StudentId = role == LearnAble.BE.Services.Enums.UserRole.Student ? userId : null,
            LecturerId = role == LearnAble.BE.Services.Enums.UserRole.Lecturer ? userId : null,
            PublishedOnly = true
        };
        Require(role is LearnAble.BE.Services.Enums.UserRole.Student or LearnAble.BE.Services.Enums.UserRole.Lecturer, "Personal schedules are for students and lecturers.");
        var page = await _repository.GetSchedulesAsync(filter, cancellationToken);
        var scheduleIds = page.Items.Select(x => x.ExamScheduleId).ToList();
        var personalSeats = role == LearnAble.BE.Services.Enums.UserRole.Student ? await _repository.GetPersonalSeatsAsync(scheduleIds, userId, cancellationToken) : new List<StudentExamSheet>();
        var personalAssignments = role == LearnAble.BE.Services.Enums.UserRole.Lecturer ? await _repository.GetPersonalInvigilatorsAsync(scheduleIds, userId, cancellationToken) : new List<InvigilatorAssignment>();
        var imageShiftIds = await _repository.GetShiftIdsWithImagesAsync(page.Items.Select(s => s.ExamShiftId).Distinct().ToList(), cancellationToken);
        var items = page.Items.Select(schedule => new MyExamScheduleDto(MapSchedule(schedule), personalSeats.FirstOrDefault(x => x.Enrollment.ExamScheduleId == schedule.ExamScheduleId)?.Seat.SeatCode, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(personalAssignments.FirstOrDefault(x => x.ExamScheduleId == schedule.ExamScheduleId)?.AssignmentRole), imageShiftIds.Contains(schedule.ExamShiftId))).ToList();
        return new PagedResult<MyExamScheduleDto>
        {
            Items = items,
            TotalCount = page.TotalCount,
            PageNumber = query.Page,
            PageSize = query.PageSize
        };
    }
}
