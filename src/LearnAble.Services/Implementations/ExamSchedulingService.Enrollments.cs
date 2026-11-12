using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService
{
    public async Task<List<ExamEnrollmentDto>> GetEnrollmentsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
        return (await _repository.GetEnrollmentsAsync(scheduleId, cancellationToken)).Select(MapEnrollment).ToList();
    }

    public Task<List<ExamEnrollmentDto>> AddEnrollmentsAsync(Guid scheduleId, AddExamEnrollmentsRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            EnsureDraft(schedule);
            Require(request.Students is { Count: > 0 and <= 500 } && request.Students.All(x => x is not null), "Provide between 1 and 500 students.");
            var selections = request.Students!;
            var ids = selections.Select(x => x.StudentId).ToList();
            Require(ids.All(x => x != Guid.Empty) && ids.Distinct().Count() == ids.Count, "Student IDs must be nonempty and unique.");
            var students = await _repository.GetStudentsAsync(ids, cancellationToken);
            Require(students.Count == ids.Count, "A student was not found in the university.");
            Require(
                students.All(x => x.AppUser.UniversityId == schedule.ExamSubject.Subject.UniversityId && x.AppUser.Status == UserStatus.Active && x.AppUser.Role == UserRole.Student && x.EnrollmentStatus == EnrollmentStatus.Studying),
                "All students must be active, studying and in the exam university."
            );
            var existing = await _repository.GetEnrollmentsAsync(scheduleId, cancellationToken);
            Require(
                !existing.Any(x => ids.Contains(x.StudentId) && x.Status == ExamEnrollmentStatus.Registered),
                "A student is already enrolled in this schedule.",
                ExamSchedulingError.Conflict
            );
            foreach (var selection in selections)
            {
                ValidateExtraTime(schedule.ExamSubject, schedule.ExamShift, schedule.EntryClosesAt, selection.ExtraTimeMinutes);
                Require(selection.AccommodationNotes?.Length is null or <= 2000, "Accommodation notes cannot exceed 2000 characters.");
            }

            Require(
                (await FindConflictsAsync(schedule.ExamShift, ids, new List<Guid>(), scheduleId, cancellationToken, schedule.EffectiveRoomId)).Count == 0,
                "A student has an overlapping schedule.",
                ExamSchedulingError.Conflict
            );
            var byId = students.ToDictionary(x => x.UserId);
            var result = new List<ExamEnrollmentDto>();
            foreach (var selection in selections)
            {
                var enrollment = existing.SingleOrDefault(x => x.StudentId == selection.StudentId);
                if (enrollment is null)
                {
                    enrollment = new ExamEnrollment
                    {
                        ExamScheduleId = scheduleId,
                        StudentId = selection.StudentId,
                        Student = byId[selection.StudentId]
                    };
                    _repository.AddEnrollment(enrollment);
                }

                enrollment.Status = ExamEnrollmentStatus.Registered;
                enrollment.RegisteredAt = DateTimeOffset.UtcNow;
                enrollment.ExtraTimeMinutes = selection.ExtraTimeMinutes;
                enrollment.AccommodationNotes = selection.AccommodationNotes?.Trim();
                result.Add(MapEnrollment(enrollment));
            }

            return result;
        },
            cancellationToken
        );
    }

    public Task<ExamEnrollmentDto> UpdateEnrollmentAsync(Guid scheduleId, Guid enrollmentId, UpdateExamEnrollmentRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            EnsureDraft(schedule);
            var enrollment = Found((await _repository.GetEnrollmentsAsync(scheduleId, cancellationToken)).SingleOrDefault(x => x.EnrollmentId == enrollmentId));
            Require(enrollment.Status == ExamEnrollmentStatus.Registered, "Enrollment is cancelled.", ExamSchedulingError.Conflict);
            ValidateExtraTime(schedule.ExamSubject, schedule.ExamShift, schedule.EntryClosesAt, request.ExtraTimeMinutes);
            Require(request.AccommodationNotes?.Length is null or <= 2000, "Accommodation notes cannot exceed 2000 characters.");
            enrollment.ExtraTimeMinutes = request.ExtraTimeMinutes;
            enrollment.AccommodationNotes = request.AccommodationNotes?.Trim();
            return MapEnrollment(enrollment);
        },
            cancellationToken
        );
    }

    public async Task CancelEnrollmentAsync(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken)
    {
        await WriteAsync(
            async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            EnsureDraft(schedule);
            var enrollment = Found((await _repository.GetEnrollmentsAsync(scheduleId, cancellationToken)).SingleOrDefault(x => x.EnrollmentId == enrollmentId));
            enrollment.Status = ExamEnrollmentStatus.Cancelled;
            _repository.RemoveSheets((await _repository.GetSheetsAsync(scheduleId, cancellationToken)).Where(x => x.EnrollmentId == enrollmentId));
            return true;
        },
            cancellationToken
        );
    }

    public async Task<List<InvigilatorAssignmentDto>> GetInvigilatorsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
        return (await _repository.GetInvigilatorsAsync(scheduleId, cancellationToken)).Select(MapInvigilator).ToList();
    }

    public Task<List<InvigilatorAssignmentDto>> SetInvigilatorsAsync(Guid scheduleId, SetInvigilatorsRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            EnsureDraft(schedule);
            Require(request.Invigilators is { Count: <= 50 } && request.Invigilators.All(x => x is not null), "Provide at most 50 invigilators.");
            var selections = request.Invigilators!;
            var ids = selections.Select(x => x.LecturerId).ToList();
            Require(ids.All(x => x != Guid.Empty) && ids.Distinct().Count() == ids.Count, "Lecturer IDs must be nonempty and unique.");
            Require(selections.All(x => Enum.IsDefined(x.AssignmentRole)), "Invalid invigilator role.");
            Require(selections.Count(x => x.AssignmentRole == LearnAble.BE.Services.Enums.InvigilatorRole.Chief) <= 1, "Only one Chief can be assigned.");
            var lecturers = await _repository.GetLecturersAsync(ids, cancellationToken);
            Require(lecturers.Count == ids.Count, "A lecturer was not found in the university.");
            Require(
                lecturers.All(x => x.AppUser.UniversityId == schedule.ExamSubject.Subject.UniversityId && x.AppUser.Role == UserRole.Lecturer && x.AppUser.Status == UserStatus.Active),
                "Lecturers must be active and in the exam university."
            );
            Require(
                (await FindConflictsAsync(schedule.ExamShift, new List<Guid>(), ids, scheduleId, cancellationToken, schedule.EffectiveRoomId)).Count == 0,
                "An invigilator has an overlapping schedule.",
                ExamSchedulingError.Conflict
            );
            if (schedule.InvigilationSlotId.HasValue)
            {
                var check = await _availability.CheckAsync(schedule.InvigilationSlotId.Value, schedule.ExamSubjectId, schedule.ExamShift.StartsAt, schedule.ExamShift.EndsAt, ids, scheduleId, cancellationToken);
                Require(check.IsValid, string.Join(" ", check.Issues.Select(issue => issue.Message)), ExamSchedulingError.Conflict);
            }
            var existing = await _repository.GetInvigilatorsAsync(scheduleId, cancellationToken);
            foreach (var assignment in existing)
            {
                assignment.Status = InvigilatorAssignmentStatus.Cancelled;
            }

            // Release the unique Chief slot before assigning the replacement in this transaction.
            await _repository.SaveChangesAsync(cancellationToken);
            var result = new List<InvigilatorAssignmentDto>();
            foreach (var selection in selections)
            {
                var assignment = existing.SingleOrDefault(x => x.LecturerId == selection.LecturerId);
                if (assignment is null)
                {
                    assignment = new InvigilatorAssignment
                    {
                        ExamScheduleId = scheduleId,
                        LecturerId = selection.LecturerId,
                        Lecturer = lecturers.Single(x => x.UserId == selection.LecturerId)
                    };
                    _repository.AddInvigilator(assignment);
                }

                assignment.AssignmentRole = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(selection.AssignmentRole);
                assignment.AssignedAt = DateTimeOffset.UtcNow;
                assignment.Status = InvigilatorAssignmentStatus.Assigned;
                result.Add(MapInvigilator(assignment));
            }

            return result;
        },
            cancellationToken
        );
    }
}
