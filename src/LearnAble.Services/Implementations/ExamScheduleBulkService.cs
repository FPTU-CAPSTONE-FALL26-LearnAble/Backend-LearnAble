using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamScheduleBulkService : IExamScheduleBulkService
{
    private readonly IExamSchedulingRepository _scheduling;
    private readonly IExamScheduleBulkRepository _repository;
    private readonly ExamScheduleAllocationPlanner _planner;
    private readonly TimeProvider _time;
    private readonly IInvigilationSchedulingPolicy _availability;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record CreationRecord(Guid UniversityId, string RequestHash, string PlanHash, BulkExamScheduleCreatedDto Response);

    public ExamScheduleBulkService(IExamSchedulingRepository scheduling, IExamScheduleBulkRepository repository,
        ExamScheduleAllocationPlanner planner, TimeProvider time, IInvigilationSchedulingPolicy availability)
    {
        _scheduling = scheduling;
        _repository = repository;
        _planner = planner;
        _time = time;
        _availability = availability;
    }

    public Task<BulkExamSchedulePlanDto> PreviewAsync(BulkExamScheduleRequest request, Guid actorId, CancellationToken ct)
    {
        return Run(async () =>
        {
            await ActorAsync(actorId, ct);
            var normalized = Normalize(request);
            return await BuildAsync(normalized, ct);
        });
    }

    public Task<BulkExamScheduleCreatedDto> CreateAsync(BulkExamScheduleRequest request, string expectedPlanHash, Guid actorId, CancellationToken ct)
    {
        return Run(async () =>
        {
            var actor = await ActorAsync(actorId, ct);
            var normalized = Normalize(request);
            if (expectedPlanHash is null || expectedPlanHash.Length != 64 || !expectedPlanHash.All(Uri.IsHexDigit))
            {
                throw new InvalidRequestException("expectedPlanHash must be the SHA-256 returned by preview.");
            }
            await using var transaction = await _scheduling.BeginSchedulingAsync(ct);
            var requestHash = Hash(HashableRequest(normalized));
            var previous = await _repository.GetCreationAsync(actorId, actor.UniversityId!.Value, request.RequestId, ct);
            if (previous is not null)
            {
                var receipt = JsonSerializer.Deserialize<CreationRecord>(previous.Changes, Json)
                    ?? throw new BulkExamSchedulingException("INVALID_CREATION_RECORD", "The original creation record is unavailable.");
                if (receipt.UniversityId != actor.UniversityId || receipt.RequestHash != requestHash || receipt.PlanHash != expectedPlanHash)
                {
                    throw new BulkExamSchedulingException("REQUEST_ID_REUSED", "This requestId was already used with a different request.");
                }
                if (transaction is not null)
                {
                    await transaction.CommitAsync(ct);
                }
                return receipt.Response;
            }
            var plan = await BuildAsync(normalized, ct);
            if (!plan.IsValid)
            {
                throw new BulkExamSchedulingException("INVALID_ALLOCATION", "Cannot allocate the selected resources.", plan);
            }
            if (plan.PlanHash != expectedPlanHash)
            {
                throw new BulkExamSchedulingException("PLAN_CHANGED", "Resources or the allocation changed. Preview again.", plan);
            }
            var now = _time.GetUtcNow();
            now = now.AddTicks(-(now.Ticks % 10));
            var schedules = PersistPlan(normalized, plan, now);
            var response = new BulkExamScheduleCreatedDto(request.RequestId, plan.PlanHash!, now, schedules);
            _repository.AddCreationAudit(new AuditLog
            {
                ActorId = actorId, Action = "CreateExamSchedulesBulk", EntityType = "BulkExamScheduling", EntityId = request.RequestId,
                OccurredAt = now, Changes = JsonSerializer.Serialize(new CreationRecord(actor.UniversityId!.Value, requestHash, plan.PlanHash!, response), Json)
            });
            await _scheduling.SaveChangesAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return response;
        });
    }

    private List<BulkCreatedScheduleDto> PersistPlan(BulkExamScheduleRequest request, BulkExamSchedulePlanDto plan, DateTimeOffset now)
    {
        var result = new List<BulkCreatedScheduleDto>();
        foreach (var room in plan.Rooms)
        {
            var shift = new ExamShift { ExamRoomId = room.RoomId, Name = request.Name, StartsAt = request.StartsAt, EndsAt = request.EndsAt };
            var schedule = new ExamSchedule
            {
                AttendancePolicyVersion = 1,
                ExamSubjectId = request.ExamSubjectId,
                ExamShiftId = shift.ExamShiftId,
                ExamShift = shift,
                EntryOpensAt = request.EntryOpensAt,
                EntryClosesAt = request.EntryClosesAt,
                InvigilationSlotId = request.InvigilationSlotId
            };
            _scheduling.AddShift(shift);
            _scheduling.AddSchedule(schedule);
            foreach (var student in room.Students)
            {
                var enrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, ExamSchedule = schedule,
                    StudentId = student.StudentId, ExtraTimeMinutes = student.ExtraTimeMinutes,
                    AccommodationNotes = student.AccommodationNotes, RegisteredAt = now };
                _scheduling.AddEnrollment(enrollment);
                _scheduling.AddSheet(new StudentExamSheet { EnrollmentId = enrollment.EnrollmentId, Enrollment = enrollment, SeatId = student.SeatId });
            }
            foreach (var lecturer in room.Invigilators)
            {
                _scheduling.AddInvigilator(new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId,
                    ExamSchedule = schedule, LecturerId = lecturer.LecturerId, AssignedAt = now,
                    AssignmentRole = lecturer.IsChief ? InvigilatorRole.Chief : InvigilatorRole.Assistant });
            }
            result.Add(new(room.RoomId, shift.ExamShiftId, schedule.ExamScheduleId, room.Students.Count, room.Invigilators.Count));
        }
        return result;
    }

    private async Task<AppUser> ActorAsync(Guid actorId, CancellationToken ct)
    {
        var actor = await _repository.GetActorAsync(actorId, ct);
        if (actor is null || actor.Role != UserRole.Examiner || actor.Status != UserStatus.Active)
        {
            throw new AccessDeniedException("An active Examiner account in this university is required.");
        }
        return actor;
    }

    private async Task<BulkExamSchedulePlanDto> BuildAsync(BulkExamScheduleRequest request, CancellationToken ct)
    {
        if (request.StartsAt <= _time.GetUtcNow())
        {
            throw new InvalidRequestException("The shift must start in the future.");
        }
        var exam = await _scheduling.GetExamSubjectAsync(request.ExamSubjectId, ct)
            ?? throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Exam not found in this university.");
        if (exam.Purpose == "Practice")
            throw new ExamSchedulingException(ExamSchedulingError.Conflict, "Use Lecturer Practice sessions without rooms.", "PRACTICE_SESSION_REQUIRED");
        if (exam.RequiresSealing)
        {
            return new BulkExamSchedulePlanDto(request.RequestId, false, null, [], request.RoomIds, request.LecturerIds,
                [new BulkScheduleIssueDto("SHARED_SHIFT_REQUIRED", "ExamSubject", exam.ExamSubjectId, null,
                    "Use the shared shift lifecycle for a sealed exam.")]);
        }
        var resources = await _repository.GetResourcesAsync(request.RoomIds, request.Students.Select(student => student.StudentId).ToList(),
            request.LecturerIds, request.StartsAt, request.EndsAt, ct);
        if (resources.Rooms.Count != request.RoomIds.Count || resources.Students.Count != request.Students.Count || resources.Lecturers.Count != request.LecturerIds.Count)
        {
            throw new ExamSchedulingException(ExamSchedulingError.NotFound, "A selected room, student profile or lecturer profile was not found in this university.");
        }
        var conflicts = new List<BulkScheduleIssueDto>();
        conflicts.AddRange(resources.OverlappingShifts.Select(shift => new BulkScheduleIssueDto("ROOM_OVERLAP", "Room", shift.ExamRoomId, null, "The room already has an overlapping shift.")));
        conflicts.AddRange(resources.StudentReservations.Select(enrollment => new BulkScheduleIssueDto("STUDENT_OVERLAP", "Student", enrollment.StudentId, enrollment.ExamScheduleId, "The student has an overlapping schedule.")));
        conflicts.AddRange(resources.LecturerReservations.Select(assignment => new BulkScheduleIssueDto("LECTURER_OVERLAP", "Lecturer", assignment.LecturerId, assignment.ExamScheduleId, "The lecturer has an overlapping invigilation assignment.")));
        InvigilationSelectionCheckDto? availability = null;
        if (request.InvigilationSlotId.HasValue)
        {
            availability = await _availability.CheckAsync(request.InvigilationSlotId.Value, request.ExamSubjectId, request.StartsAt, request.EndsAt, request.LecturerIds, null, ct);
            conflicts.AddRange(availability.Issues);
        }
        var input = new BulkAllocationInputDto(exam.Name, exam.Status == ExamSubjectStatus.Archived, exam.DurationMinutes,
            exam.Semester.StartDate, exam.Semester.EndDate, ExamCameraPolicy.RequiresCameraSeat(exam.CameraRequired, exam.CameraUnavailablePolicy),
            resources.Rooms.OrderBy(room => room.ExamRoomId).Select(room => new BulkScheduleRoomInputDto(room.ExamRoomId, room.RoomCode, room.Name, room.IsActive,
                resources.Seats.Where(seat => seat.ExamRoomId == room.ExamRoomId).Select(seat => new BulkScheduleSeatDto(seat.SeatId,
                    seat.SeatCode, seat.RowNumber, seat.ColumnNumber, seat.IsAvailable, seat.HasComputer, seat.HasCamera)).ToList())).ToList(),
            resources.Students.OrderBy(student => student.UserId).Select(student => new BulkSchedulePersonDto(student.UserId, student.AppUser.FullName,
                student.AppUser.Status == UserStatus.Active && student.AppUser.Role == UserRole.Student && student.EnrollmentStatus == EnrollmentStatus.Studying)).ToList(),
            resources.Lecturers.OrderBy(lecturer => lecturer.UserId).Select(lecturer => new BulkSchedulePersonDto(lecturer.UserId, lecturer.AppUser.FullName,
                lecturer.AppUser.Status == UserStatus.Active && lecturer.AppUser.Role == UserRole.Lecturer)).ToList(),
            conflicts.OrderBy(issue => issue.Code, StringComparer.Ordinal).ThenBy(issue => issue.ResourceId).ThenBy(issue => issue.ConflictingScheduleId).ToList());
        var plan = _planner.Build(request, input);
        if (!plan.IsValid) return plan;
        var planHash = availability is null
            ? Hash(new { request = HashableRequest(request), input, cameraRequired = exam.CameraRequired, cameraPolicy = exam.CameraUnavailablePolicy, plan })
            : Hash(new { request = HashableRequest(request), input, cameraRequired = exam.CameraRequired, cameraPolicy = exam.CameraUnavailablePolicy, availability = availability.Fingerprint, plan });
        return plan with { PlanHash = planHash };
    }

    private static object HashableRequest(BulkExamScheduleRequest request)
    {
        // Match the exact pre-integration JSON field order for unlinked requests,
        // preserving both prior preview hashes and stored creation retry hashes.
        if (request.InvigilationSlotId.HasValue) return request;
        return new { request.RequestId, request.ExamSubjectId, request.Name, request.StartsAt, request.EndsAt, request.EntryOpensAt,
            request.EntryClosesAt, request.RoomIds, request.Students, request.LecturerIds, request.InvigilatorsPerRoom };
    }

    private static string Hash<T>(T value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, Json)))).ToLowerInvariant();
    }

    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await action());
        return result;
    }
}
