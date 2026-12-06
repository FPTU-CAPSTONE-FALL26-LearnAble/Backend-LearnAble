using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService : IExamRoomOperationService
{
    private readonly IExamRoomOperationRepository _repository;
    private readonly IExamAttemptStatusReader _attempts;
    private readonly TimeProvider _time;
    private readonly IExamAttendanceFinalizationService? _attendanceFinalizer;
    private readonly IExamRoomChangePublisher? _changes;
    public ExamRoomOperationService(
        IExamRoomOperationRepository repository,
        IExamAttemptStatusReader attempts,
        TimeProvider time,
        IExamAttendanceFinalizationService? attendanceFinalizer = null,
        IExamRoomChangePublisher? changes = null
    )
    {
        _repository = repository;
        _attempts = attempts;
        _time = time;
        _attendanceFinalizer = attendanceFinalizer;
        _changes = changes;
    }

    private static void Require(
        bool condition,
        string message,
        ExamRoomOperationError error = ExamRoomOperationError.Conflict,
        string? code = null
    )
    {
        if (!condition)
        {
            throw new ExamRoomOperationException(error, message, code);
        }
    }

    private static T Found<T>(T? entity)
        where T : class
    {
        return entity ?? throw new ExamRoomOperationException(ExamRoomOperationError.NotFound, "Resource not found in the university.");
    }

    private async Task<(ExamSchedule Schedule, InvigilatorAssignment Assignment)> AuthorizeAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
        var assignment = await _repository.GetAssignmentAsync(scheduleId, lecturerId, cancellationToken);
        Require(assignment is not null, "You are not assigned to this exam room.", ExamRoomOperationError.Forbidden);
        var user = assignment!.Lecturer.AppUser;
        Require(user.Role == UserRole.Lecturer && user.Status == UserStatus.Active && user.UniversityId == schedule.EffectiveRoom.UniversityId, "An active assigned Lecturer account is required.", ExamRoomOperationError.Forbidden);
        return (schedule, assignment);
    }

    private async Task<(ExamEnrollment Enrollment, StudentExamSheet Sheet)> GetAttendanceAsync(ExamSchedule schedule, Guid enrollmentId, CancellationToken cancellationToken)
    {
        var enrollment = Found(await _repository.GetEnrollmentAsync(schedule.ExamScheduleId, enrollmentId, cancellationToken));
        Require(enrollment.Status == ExamEnrollmentStatus.Registered, "Enrollment is cancelled.");
        var sheet = Found(await _repository.GetSheetAsync(enrollmentId, cancellationToken));
        Require(sheet.Seat.ExamRoomId == schedule.EffectiveRoomId, "Assigned seat is not in the scheduled room.");
        return (enrollment, sheet);
    }

    private async Task<T> WriteAsync<T>(Guid scheduleId, ExamRoomChangeKind changeKind, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginOperationAsync(cancellationToken);
        var result = await action();
        await _repository.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        _changes?.Publish(scheduleId, changeKind);
        return result;
    }

    private static ExamAttendanceDto MapAttendance(ExamEnrollment enrollment, StudentExamSheet sheet)
    {
        return new ExamAttendanceDto(
            enrollment.EnrollmentId,
            enrollment.StudentId,
            sheet.SeatId,
            sheet.Seat.SeatCode,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(sheet.AttendanceStatus),
            sheet.CheckedInAt,
            sheet.CheckedInBy,
            sheet.CheckedOutAt,
            sheet.CheckedOutBy,
            sheet.AbsentAt,
            sheet.AbsentBy,
            sheet.AbsenceRecordedAutomatically,
            sheet.AttendanceRevision
        );
    }

    private static ExamRoomStudentDto MapStudent(ExamEnrollment enrollment, StudentExamSheet? sheet, ExamAttemptStatusDto attempt)
    {
        return new ExamRoomStudentDto(
            enrollment.EnrollmentId,
            enrollment.StudentId,
            enrollment.Student.AppUser.UserCode,
            enrollment.Student.AppUser.FullName,
            sheet?.SeatId,
            sheet?.Seat.SeatCode,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(sheet?.AttendanceStatus ?? ExamAttendanceStatus.NotCheckedIn),
            sheet?.CheckedInAt,
            sheet?.CheckedInBy,
            sheet?.CheckedOutAt,
            sheet?.CheckedOutBy,
            attempt.Progress,
            attempt.AttemptId,
            sheet?.AbsentAt,
            sheet?.AbsentBy,
            sheet?.AbsenceRecordedAutomatically ?? false,
            sheet?.AttendanceRevision ?? 0, enrollment.Student.AppUser.Photo is not null
        );
    }

    private static ExamAttemptStatusDto StatusFor(Guid enrollmentId, IReadOnlyDictionary<Guid, ExamAttemptStatusDto> statuses)
    {
        if (statuses.TryGetValue(enrollmentId, out var status) && status.EnrollmentId == enrollmentId && Enum.IsDefined(status.Progress))
        {
            return status;
        }

        return new ExamAttemptStatusDto(enrollmentId, ExamAttemptProgress.Unknown);
    }

    private async Task<ExamAttemptStatusDto> RequireAttemptStatusAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var statuses = await _attempts.GetStatusesAsync(new[] { enrollmentId }, cancellationToken);
        var status = StatusFor(enrollmentId, statuses);
        Require(status.Progress != ExamAttemptProgress.Unknown, "Attempt status integration is unavailable. This operation cannot safely continue.", ExamRoomOperationError.AttemptStatusUnavailable);
        return status;
    }

    private void Audit(
        Guid actorId,
        ExamSchedule schedule,
        string action,
        Guid entityId,
        object? before,
        object? after
    )
    {
        _repository.AddAudit(new AuditLog { ActorId = actorId, Action = action, EntityType = action is "OpenExamRoom" or "CloseExamRoom" ? "ExamSchedule" : "StudentExamSheet", EntityId = entityId, OccurredAt = _time.GetUtcNow(), Changes = JsonSerializer.Serialize(new { universityId = schedule.EffectiveRoom.UniversityId, examScheduleId = schedule.ExamScheduleId, before, after }) });
    }

    public async Task<PagedResult<ExamRoomStudentDto>> GetStudentsAsync(
        Guid scheduleId,
        Guid lecturerId,
        ExamRoomStudentQueryParameters query,
        CancellationToken cancellationToken
    )
    {
        await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
        Require(query.PageNumber is >= 1 and <= 1_000_000 && query.PageSize is >= 1 and <= 100 && query.Search?.Length is null or <= 100, "Invalid pagination or search text.", ExamRoomOperationError.InvalidRequest);
        Require(!query.AttendanceStatus.HasValue || Enum.IsDefined(query.AttendanceStatus.Value), "Invalid attendance status.", ExamRoomOperationError.InvalidRequest);
        var page = await _repository.GetStudentsAsync(scheduleId, new ExamRoomStudentFilter(query.PageNumber, query.PageSize, query.Search, LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(query.AttendanceStatus)), cancellationToken);
        var statuses = await _attempts.GetStatusesAsync(page.Items.Select(x => x.Enrollment.EnrollmentId).ToList(), cancellationToken);
        return new PagedResult<ExamRoomStudentDto>
        {
            Items = page.Items.Select(x => MapStudent(x.Enrollment, x.Sheet, StatusFor(x.Enrollment.EnrollmentId, statuses))).ToList(),
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<ExamSeatMapDto> GetSeatMapAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        var(schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
        var seats = await _repository.GetRoomSeatsAsync(schedule.EffectiveRoomId, cancellationToken);
        var sheets = await _repository.GetActiveSheetsAsync(scheduleId, cancellationToken);
        Require(sheets.Select(x => x.SeatId).Distinct().Count() == sheets.Count, "Seat allocation contains duplicate assignments.");
        var bySeat = sheets.ToDictionary(x => x.SeatId);
        var statuses = await _attempts.GetStatusesAsync(sheets.Select(x => x.EnrollmentId).ToList(), cancellationToken);
        var items = seats.Select(seat =>
        {
            ExamRoomStudentDto? student = null;
            if (bySeat.TryGetValue(seat.SeatId, out var sheet))
            {
                sheet.Seat = seat;
                student = MapStudent(sheet.Enrollment, sheet, StatusFor(sheet.EnrollmentId, statuses));
            }

            return new ExamSeatMapItemDto(seat.SeatId, seat.SeatCode, seat.RowNumber, seat.ColumnNumber, seat.IsAvailable, seat.HasComputer, seat.HasCamera, student);
        }).ToList();
        return new ExamSeatMapDto(scheduleId, schedule.ExamShiftId, schedule.EffectiveRoomId, schedule.EffectiveRoom.Name, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status), schedule.ExamShift.StartsAt, schedule.ExamShift.EndsAt, items);
    }
}
