using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;
public sealed class ExamAttendanceFinalizationService : IExamAttendanceFinalizationService
{
    private readonly IExamAttendanceFinalizationRepository _repository;
    private readonly TimeProvider _time;
    private readonly IExamRoomChangePublisher? _changes;
    private readonly ILogger<ExamAttendanceFinalizationService> _logger;
    public ExamAttendanceFinalizationService(IExamAttendanceFinalizationRepository repository, TimeProvider time, ILogger<ExamAttendanceFinalizationService> logger, IExamRoomChangePublisher? changes = null)
    {
        _repository = repository;
        _time = time;
        _logger = logger;
        _changes = changes;
    }

    public async Task FinalizeDueAsync(CancellationToken cancellationToken)
    {
        var scheduleIds = await _repository.GetDueScheduleIdsAsync(_time.GetUtcNow(), 50, cancellationToken);
        foreach (var scheduleId in scheduleIds)
        {
            try
            {
                await FinalizeAsync(scheduleId, cancellationToken);
            }
            catch (Exception exception)when (exception is not OperationCanceledException)
            {
                // Leave the room pending so the next pass retries it; other rooms can still finish.
                _logger.LogError(exception, "Attendance finalization failed for schedule {ScheduleId}; it will be retried.", scheduleId);
            }
        }
    }

    public Task FinalizeAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return LearnAble.BE.Services.Execution.ServiceExceptionBoundary.ExecuteAsync(() => FinalizeAttendanceAsync(scheduleId, cancellationToken));
    }

    private async Task FinalizeAttendanceAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginOperationAsync(cancellationToken);
        var schedule = await _repository.GetScheduleAsync(scheduleId, cancellationToken);
        var now = _time.GetUtcNow();
        if (schedule is null || schedule.AttendancePolicyVersion != 1 || schedule.AttendanceFinalizedAt.HasValue || schedule.ResultsReleasedAt.HasValue || schedule.Status is not (ExamScheduleStatus.Published or ExamScheduleStatus.Open or ExamScheduleStatus.Closed))
        {
            return;
        }

        var effectiveAt = schedule.Status == ExamScheduleStatus.Closed && schedule.ClosedAt.HasValue && schedule.ClosedAt.Value < schedule.ExamShift.EndsAt
            ? schedule.ClosedAt.Value : schedule.ExamShift.EndsAt;
        if (now < effectiveAt) { return; }

        if (await _repository.HasMissingSheetsAsync(scheduleId, cancellationToken))
        {
            throw new ExamRoomOperationException(ExamRoomOperationError.Conflict, "Attendance sheets are missing. Repair seat allocation before finalizing attendance.", "ATTENDANCE_INCOMPLETE");
        }

        var sheets = await _repository.GetRegisteredSheetsAsync(scheduleId, cancellationToken);
        foreach (var sheet in sheets)
        {
            if (sheet.AttendanceStatus != ExamAttendanceStatus.NotCheckedIn || sheet.CheckedInAt.HasValue || sheet.CheckedOutAt.HasValue || await _repository.HasAttemptAsync(sheet.EnrollmentId, cancellationToken))
            {
                continue;
            }

            sheet.AttendanceStatus = ExamAttendanceStatus.Absent;
            sheet.AbsentAt = effectiveAt;
            sheet.AbsentBy = null;
            sheet.AbsenceRecordedAutomatically = true;
            _repository.TouchAttendance(sheet);
            _repository.AddAttendanceEvent(new ExamAttendanceEvent { EnrollmentId = sheet.EnrollmentId, UniversityId = schedule.EffectiveRoom.UniversityId, OperationId = Guid.NewGuid(), ActorId = null, Action = "AutoMarkAbsent", PreviousStatus = ExamAttendanceStatus.NotCheckedIn, NewStatus = ExamAttendanceStatus.Absent, EffectiveAt = effectiveAt, RecordedAt = now });
        }

        schedule.AttendanceFinalizedAt = now;
        await _repository.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        _changes?.Publish(scheduleId, ExamRoomChangeKind.AttendanceFinalized);
    }
}
