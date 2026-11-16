using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamRoomOperationService
{
    public Task<ExamAttendanceDto> MarkAbsentAsync(
        Guid scheduleId,
        Guid enrollmentId,
        Guid lecturerId,
        uint expectedRevision,
        ExamAbsenceRequest request,
        CancellationToken cancellationToken
    )
    {
        return RunAttendanceCommandAsync(() => ChangeAbsenceAsync(scheduleId, enrollmentId, lecturerId, expectedRevision, request, false, cancellationToken));
    }

    public Task<ExamAttendanceDto> UndoAbsenceAsync(
        Guid scheduleId,
        Guid enrollmentId,
        Guid lecturerId,
        uint expectedRevision,
        ExamAbsenceRequest request,
        CancellationToken cancellationToken
    )
    {
        return RunAttendanceCommandAsync(() => ChangeAbsenceAsync(scheduleId, enrollmentId, lecturerId, expectedRevision, request, true, cancellationToken));
    }

    private static async Task<ExamAttendanceDto> RunAttendanceCommandAsync(Func<Task<ExamAttendanceDto>> command)
    {
        ExamAttendanceDto result = null !;
        await LearnAble.BE.Services.Execution.ServiceExceptionBoundary.ExecuteAsync(async () =>
        {
            result = await command();
        });
        return result;
    }

    private async Task<ExamAttendanceDto> ChangeAbsenceAsync(
        Guid scheduleId,
        Guid enrollmentId,
        Guid lecturerId,
        uint expectedRevision,
        ExamAbsenceRequest request,
        bool undo,
        CancellationToken cancellationToken
    )
    {
        Require(request.OperationId != Guid.Empty && request.Note?.Length is null or <= 500, "A nonempty operationId and a note of at most 500 characters are required.", ExamRoomOperationError.InvalidRequest);
        await using var transaction = await _repository.BeginOperationAsync(cancellationToken);
        var(schedule, _) = await AuthorizeAsync(scheduleId, lecturerId, cancellationToken);
        var(enrollment, sheet) = await GetAttendanceAsync(schedule, enrollmentId, cancellationToken);
        var action = undo ? "UndoAbsence" : "MarkAbsent";
        var previousOperation = await _repository.GetAttendanceEventAsync(enrollmentId, request.OperationId, cancellationToken);
        if (previousOperation is not null)
        {
            Require(previousOperation.ActorId == lecturerId && previousOperation.Action == action && previousOperation.Note == request.Note, "This operationId was already used for a different request.");
            // A retry returns current attendance, without reversing subsequent operations.
            return MapAttendance(enrollment, sheet)with
            {
                Replayed = true
            };
        }

        var now = _time.GetUtcNow();
        Require(schedule.Status is ExamScheduleStatus.Published or ExamScheduleStatus.Open, "Absence can only be changed in a published or open room.");
        Require(now < schedule.ExamShift.EndsAt && !schedule.AttendanceFinalizedAt.HasValue, "The shift has ended. Attendance is locked.", code: "ATTENDANCE_LOCKED");
        Require(!schedule.ResultsReleasedAt.HasValue, "Released attendance is immutable.");
        if (sheet.AttendanceRevision != expectedRevision)
        {
            throw new ExamAuthoringException(ExamError.PreconditionFailed, "Attendance changed. Reload and retry.");
        }

        Require(!await _repository.HasAttemptAsync(enrollmentId, cancellationToken), "A student with an attempt cannot be marked absent or have absence undone.");
        Require(!sheet.CheckedInAt.HasValue && !sheet.CheckedOutAt.HasValue, "Only students who have not checked in can have absence changed.");
        var expectedStatus = undo ? ExamAttendanceStatus.Absent : ExamAttendanceStatus.NotCheckedIn;
        Require(sheet.AttendanceStatus == expectedStatus, "The attendance state does not permit this operation.");
        sheet.AttendanceStatus = undo ? ExamAttendanceStatus.NotCheckedIn : ExamAttendanceStatus.Absent;
        sheet.AbsentAt = undo ? null : now;
        sheet.AbsentBy = undo ? null : lecturerId;
        sheet.AbsenceRecordedAutomatically = false;
        _repository.TouchAttendance(sheet);
        _repository.AddAttendanceEvent(new ExamAttendanceEvent { EnrollmentId = enrollmentId, UniversityId = schedule.EffectiveRoom.UniversityId, OperationId = request.OperationId, ActorId = lecturerId, Action = action, PreviousStatus = expectedStatus, NewStatus = sheet.AttendanceStatus, RecordedAt = now, EffectiveAt = now, Note = request.Note });
        await _repository.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        _changes?.Publish(scheduleId, LearnAble.BE.Services.Interfaces.ExamRoomChangeKind.AttendanceChanged);
        return MapAttendance(enrollment, sheet);
    }
}
