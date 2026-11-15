using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamShiftAllocationService : IExamShiftAllocationService
{
    private readonly IExamShiftLifecycleRepository _shifts;
    private readonly IExamSchedulingRepository _scheduling;
    private readonly IExamScheduleBulkRepository _resources;
    private readonly IExamShiftAllocationRepository _repository;
    private readonly IInvigilationSchedulingPolicy _availability;
    private readonly IExamInvigilatorImportWorkbook _workbook;
    private readonly IUniversityAccessContext _scope;
    private readonly ExamScheduleAllocationPlanner _planner;
    private readonly TimeProvider _time;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record AllocationReceipt(Guid UniversityId, Guid ShiftId, string RequestHash, string PlanHash,
        ExamShiftAllocationAppliedDto Response);

    public ExamShiftAllocationService(IExamShiftLifecycleRepository shifts, IExamSchedulingRepository scheduling,
        IExamScheduleBulkRepository resources, IExamShiftAllocationRepository repository,
        IInvigilationSchedulingPolicy availability, IExamInvigilatorImportWorkbook workbook,
        IUniversityAccessContext scope, ExamScheduleAllocationPlanner planner, TimeProvider time)
    {
        _shifts = shifts;
        _scheduling = scheduling;
        _resources = resources;
        _repository = repository;
        _availability = availability;
        _workbook = workbook;
        _scope = scope;
        _planner = planner;
        _time = time;
    }

    private async Task<ExamShift> GetShiftAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        if (_scope.UserId is not Guid actorId || _scope.Role != "Examiner" || _scope.IsSystemAdministrator)
        {
            throw new AccessDeniedException("An active Examiner in this university is required.");
        }
        var actor = await _resources.GetActorAsync(actorId, cancellationToken);
        if (actor is null || actor.Role != UserRole.Examiner || actor.Status != UserStatus.Active || actor.UniversityId != _scope.UniversityId)
        {
            throw new AccessDeniedException("An active Examiner in this university is required.");
        }
        var shift = await _shifts.GetShiftAsync(shiftId, cancellationToken);
        if (shift?.SharedExamSubjectId is null || shift.SharedExamSubject?.Subject.UniversityId != actor.UniversityId)
        {
            throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Shared shift not found in this university.");
        }
        return shift;
    }

    private void RequireEditable(ExamShift shift)
    {
        if (shift.Status != ExamShiftStatus.Planned || shift.PublishedAt.HasValue || shift.OpenedAt.HasValue || shift.StartsAt <= _time.GetUtcNow())
        {
            throw new ExamShiftAllocationException("SHIFT_NOT_EDITABLE", "Only a future unpublished planned shift accepts allocations.");
        }
    }

    private static ExamShiftAllocationRequest Normalize(ExamShiftAllocationRequest request)
    {
        if (request.RequestId == Guid.Empty || request.Students is null || request.Students.Count is < 1 or > 10000 ||
            request.Students.Any(student => student is null || student.StudentId == Guid.Empty || student.ExtraTimeMinutes is < 0 or > 1440 || student.AccommodationNotes?.Length > 2000) ||
            request.Students.Select(student => student.StudentId).Distinct().Count() != request.Students.Count ||
            request.LecturerIds is null || request.LecturerIds.Count is < 1 or > 500 || request.LecturerIds.Contains(Guid.Empty) ||
            request.LecturerIds.Distinct().Count() != request.LecturerIds.Count || request.InvigilatorsPerRoom is < 1 or > 10)
        {
            throw new InvalidRequestException("Supply unique nonempty IDs, 1..10000 students, 1..500 lecturers and 1..10 invigilators per room.");
        }
        return request with
        {
            Students = request.Students.OrderBy(student => student.StudentId).Select(student => student with
            {
                AccommodationNotes = string.IsNullOrWhiteSpace(student.AccommodationNotes) ? null : student.AccommodationNotes.Trim()
            }).ToList(),
            LecturerIds = request.LecturerIds.Order().ToList()
        };
    }

    public Task<ExamShiftAllocationPlanDto> PreviewAsync(Guid shiftId, ExamShiftAllocationRequest request, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var normalized = Normalize(request);
            var shift = await GetShiftAsync(shiftId, cancellationToken);
            return await BuildAsync(shift, normalized, cancellationToken);
        });
    }

    public Task<ExamShiftAllocationAppliedDto> ApplyAsync(Guid shiftId, ExamShiftAllocationRequest request, string expectedPlanHash,
        uint revision, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var normalized = Normalize(request);
            if (expectedPlanHash is null || expectedPlanHash.Length != 64 || !expectedPlanHash.All(Uri.IsHexDigit))
            {
                throw new InvalidRequestException("expectedPlanHash must be the SHA-256 returned by preview.");
            }
            await using var transaction = await _scheduling.BeginSchedulingAsync(cancellationToken);
            var shift = await GetShiftAsync(shiftId, cancellationToken);
            var requestHash = Hash(normalized);
            var audit = await _repository.GetReceiptAsync(normalized.RequestId, _scope.UserId!.Value, _scope.UniversityId!.Value, cancellationToken);
            if (audit is not null)
            {
                var receipt = JsonSerializer.Deserialize<AllocationReceipt>(audit.Changes, Json)
                    ?? throw new ExamShiftAllocationException("INVALID_ALLOCATION_RECEIPT", "The allocation receipt is unavailable.");
                if (receipt.ShiftId != shiftId || receipt.RequestHash != requestHash || receipt.PlanHash != expectedPlanHash)
                {
                    throw new ExamShiftAllocationException("REQUEST_ID_REUSED", "This requestId was used with a different allocation.");
                }
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }
                return receipt.Response;
            }
            if (shift.Revision != revision)
            {
                throw new ExamAuthoringException(ExamError.PreconditionFailed, "Shift changed. Reload and preview again.");
            }
            var plan = await BuildAsync(shift, normalized, cancellationToken);
            if (!plan.IsValid)
            {
                throw new ExamShiftAllocationException("INVALID_ALLOCATION", "The selected resources cannot be allocated.", plan);
            }
            if (plan.PlanHash != expectedPlanHash)
            {
                throw new ExamShiftAllocationException("PLAN_CHANGED", "The allocation or its resources changed. Preview again.", plan);
            }
            var schedules = (await _shifts.GetSchedulesAsync(shiftId, cancellationToken)).ToDictionary(schedule => schedule.ExamScheduleId);
            var appliedAt = _time.GetUtcNow();
            appliedAt = appliedAt.AddTicks(-(appliedAt.Ticks % 10));
            foreach (var room in plan.Rooms)
            {
                PersistRoom(schedules[room.ScheduleId], room.Allocation, appliedAt);
            }
            _shifts.TouchShift(shift);
            // Flush first to capture the database-generated shift ETag in the retry receipt. Both saves share the transaction.
            await _scheduling.SaveChangesAsync(cancellationToken);
            var response = new ExamShiftAllocationAppliedDto(shiftId, normalized.RequestId, shift.Revision, plan.PlanHash!, appliedAt, plan.Rooms);
            _resources.AddCreationAudit(new AuditLog
            {
                ActorId = _scope.UserId.Value,
                EntityId = normalized.RequestId,
                EntityType = "ExamShiftAllocation",
                Action = "AllocateSharedShift",
                OccurredAt = appliedAt,
                Changes = JsonSerializer.Serialize(new AllocationReceipt(_scope.UniversityId!.Value, shiftId, requestHash, plan.PlanHash!, response), Json)
            });
            await _scheduling.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return response;
        });
    }

    private void PersistRoom(ExamSchedule schedule, BulkScheduleRoomPlanDto room, DateTimeOffset assignedAt)
    {
        foreach (var student in room.Students)
        {
            var enrollment = new ExamEnrollment
            {
                ExamScheduleId = schedule.ExamScheduleId,
                ExamSchedule = schedule,
                StudentId = student.StudentId,
                ExtraTimeMinutes = student.ExtraTimeMinutes,
                AccommodationNotes = student.AccommodationNotes,
                RegisteredAt = assignedAt
            };
            _scheduling.AddEnrollment(enrollment);
            _scheduling.AddSheet(new StudentExamSheet
            {
                EnrollmentId = enrollment.EnrollmentId,
                Enrollment = enrollment,
                SeatId = student.SeatId
            });
        }
        foreach (var invigilator in room.Invigilators)
        {
            _scheduling.AddInvigilator(new InvigilatorAssignment
            {
                ExamScheduleId = schedule.ExamScheduleId,
                ExamSchedule = schedule,
                LecturerId = invigilator.LecturerId,
                AssignmentRole = invigilator.IsChief ? InvigilatorRole.Chief : InvigilatorRole.Assistant,
                AssignedAt = assignedAt
            });
        }
    }

    private static string Hash<T>(T value)
    {
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Json))).ToLowerInvariant();
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await operation());
        return result;
    }
}
