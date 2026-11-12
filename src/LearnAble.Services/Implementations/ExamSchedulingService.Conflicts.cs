using LearnAble.BE.Services.Exams;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService
{
    private async Task<List<ExamConflictDto>> FindConflictsAsync(ExamShift shift, List<Guid> students, List<Guid> lecturers, Guid? exceptId, CancellationToken cancellationToken, Guid? roomId = null)
    {
        var schedules = await _repository.GetOverlappingSchedulesAsync(shift.StartsAt, shift.EndsAt, exceptId, cancellationToken);
        var conflicts = schedules.Where(x => x.EffectiveRoomId == (roomId ?? shift.ExamRoomId)).Select(x => new ExamConflictDto("Room", roomId ?? shift.ExamRoomId, x.ExamScheduleId, x.ExamShift.StartsAt, x.ExamShift.EndsAt)).ToList();
        var ids = schedules.Select(x => x.ExamScheduleId).ToList();
        var byId = schedules.ToDictionary(x => x.ExamScheduleId);
        foreach (var enrollment in await _repository.GetStudentReservationsAsync(ids, students, cancellationToken))
        {
            var schedule = byId[enrollment.ExamScheduleId];
            conflicts.Add(new ExamConflictDto("Student", enrollment.StudentId, schedule.ExamScheduleId, schedule.ExamShift.StartsAt, schedule.ExamShift.EndsAt));
        }

        foreach (var assignment in await _repository.GetLecturerReservationsAsync(ids, lecturers, cancellationToken))
        {
            var schedule = byId[assignment.ExamScheduleId];
            conflicts.Add(new ExamConflictDto("Lecturer", assignment.LecturerId, schedule.ExamScheduleId, schedule.ExamShift.StartsAt, schedule.ExamShift.EndsAt));
        }

        return conflicts;
    }

    public async Task<List<ExamConflictDto>> CheckConflictsAsync(ExamConflictCheckRequest request, CancellationToken cancellationToken)
    {
        Require(request.StudentIds is not null && request.LecturerIds is not null, "Student and lecturer lists are required.");
        var shift = Found(await _repository.GetShiftAsync(request.ExamShiftId, cancellationToken));
        if (request.ExcludeScheduleId.HasValue)
        {
            Found(await _repository.GetScheduleAsync(request.ExcludeScheduleId.Value, cancellationToken));
        }

        Require(
            (await _repository.GetStudentsAsync(request.StudentIds!, cancellationToken)).Count == request.StudentIds!.Distinct().Count(),
            "A student was not found in the university."
        );
        Require(
            (await _repository.GetLecturersAsync(request.LecturerIds!, cancellationToken)).Count == request.LecturerIds!.Distinct().Count(),
            "A lecturer was not found in the university."
        );
        return await FindConflictsAsync(shift, request.StudentIds!, request.LecturerIds!, request.ExcludeScheduleId, cancellationToken);
    }

    private static void ValidateExtraTime(ExamSubject exam, ExamShift shift, DateTimeOffset entryClosesAt, int extraMinutes)
    {
        Require(extraMinutes is >= 0 and <= 1440, "Extra time must be between 0 and 1440 minutes.");
        Require(
            ExamScheduleTimeRules.DurationFits(shift.EndsAt, entryClosesAt, exam.DurationMinutes, extraMinutes),
            "Full exam duration plus extra time must fit after entry closes and before the shift ends."
        );
    }

    public async Task<ExamScheduleValidationDto> ValidateScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
        var errors = new List<string>();
        var exam = schedule.ExamSubject;
        var shift = schedule.ExamShift;
        if (schedule.Status != ExamScheduleStatus.Draft)
        {
            errors.Add("Schedule is not Draft.");
        }

        if (exam.Status != ExamSubjectStatus.Ready)
        {
            errors.Add("Exam must be Ready.");
        }

        if (!await _repository.HasPublishedPaperAsync(exam.ExamSubjectId, cancellationToken))
        {
            errors.Add("Exam needs a Published paper.");
        }

        if (shift.Status != ExamShiftStatus.Planned || !schedule.EffectiveRoom.IsActive)
        {
            errors.Add("Room or shift is unavailable.");
        }

        if (shift.StartsAt <= DateTimeOffset.UtcNow)
        {
            errors.Add("Shift has already started.");
        }

        var enrollments = (await _repository.GetEnrollmentsAsync(scheduleId, cancellationToken)).Where(x => x.Status == ExamEnrollmentStatus.Registered).ToList();
        var invigilators = (await _repository.GetInvigilatorsAsync(scheduleId, cancellationToken)).Where(x => x.Status == InvigilatorAssignmentStatus.Assigned).ToList();
        var sheets = await _repository.GetSheetsAsync(scheduleId, cancellationToken);
        if (enrollments.Count == 0)
        {
            errors.Add("No students are enrolled.");
        }

        if (invigilators.Count == 0 || invigilators.Count(x => x.AssignmentRole == InvigilatorRole.Chief) != 1)
        {
            errors.Add("Assign at least one invigilator and exactly one Chief.");
        }

        if (enrollments.Any(x => x.Student.AppUser.Status != UserStatus.Active || x.Student.AppUser.Role != UserRole.Student || x.Student.EnrollmentStatus != EnrollmentStatus.Studying))
        {
            errors.Add("An enrolled student is inactive or not studying.");
        }

        if (invigilators.Any(x => x.Lecturer.AppUser.Status != UserStatus.Active || x.Lecturer.AppUser.Role != UserRole.Lecturer))
        {
            errors.Add("An assigned lecturer is inactive or has an invalid role.");
        }

        if (enrollments.Any(x => !ExamScheduleTimeRules.DurationFits(shift.EndsAt, schedule.EntryClosesAt, exam.DurationMinutes, x.ExtraTimeMinutes)))
        {
            errors.Add("Exam duration plus extra time exceeds the shift.");
        }

        var enrollmentIds = enrollments.Select(x => x.EnrollmentId).ToHashSet();
        var activeSheets = sheets.Where(x => enrollmentIds.Contains(x.EnrollmentId)).ToList();
        if (activeSheets.Count != enrollments.Count)
        {
            errors.Add("Every enrolled student needs an assigned seat.");
        }

        if (activeSheets.Select(x => x.SeatId).Distinct().Count() != activeSheets.Count)
        {
            errors.Add("A seat is assigned more than once.");
        }

        var requiresCamera = ExamCameraPolicy.RequiresCameraSeat(exam.CameraRequired, exam.CameraUnavailablePolicy);
        if (activeSheets.Any(x => x.Seat.ExamRoomId != schedule.EffectiveRoomId || !x.Seat.IsAvailable || !x.Seat.HasComputer || (requiresCamera && !x.Seat.HasCamera)))
        {
            errors.Add("An assigned seat is unavailable or does not meet the exam equipment requirements.");
        }

        if ((await FindConflictsAsync(shift, enrollments.Select(x => x.StudentId).ToList(), invigilators.Select(x => x.LecturerId).ToList(), scheduleId, cancellationToken, schedule.EffectiveRoomId)).Count != 0)
        {
            errors.Add("Room, student or invigilator has an overlapping schedule.");
        }

        if (schedule.InvigilationSlotId.HasValue)
        {
            var check = await _availability.CheckAsync(schedule.InvigilationSlotId.Value, exam.ExamSubjectId, shift.StartsAt, shift.EndsAt,
                invigilators.Select(assignment => assignment.LecturerId).ToList(), scheduleId, cancellationToken);
            errors.AddRange(check.Issues.Select(issue => issue.Message));
        }
        return new ExamScheduleValidationDto(errors.Count == 0, errors);
    }
}
