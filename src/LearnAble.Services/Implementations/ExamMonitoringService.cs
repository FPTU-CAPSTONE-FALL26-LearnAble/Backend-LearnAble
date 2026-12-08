using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class ExamMonitoringService(IExamMonitoringRepository repository, IExamIntegrityRepository access,
    IUniversityAccessContext actor, TimeProvider time) : IExamMonitoringService
{
    private static ExamRoomOperationException Missing() => new(ExamRoomOperationError.NotFound, "Monitoring resource not found.");

    public async Task<MonitoringHeartbeatResult> HeartbeatAsync(Guid attemptId, MonitoringHeartbeat request, CancellationToken cancellationToken)
    {
        if (request.ClientSessionId == Guid.Empty || request.SequenceNumber <= 0 ||
            request.CameraStatus is not ("Recording" or "PermissionDenied" or "DeviceUnavailable" or "Stopped" or "Unknown"))
        {
            throw new ExamRoomOperationException(ExamRoomOperationError.InvalidRequest, "Invalid monitoring heartbeat.");
        }
        // Authorize before acquiring a row lock, then reload after the lock to serialize with submission.
        await OwnedAttemptAsync(attemptId, cancellationToken);
        await using var transaction = await repository.LockAttemptAsync(attemptId, cancellationToken);
        var attempt = await OwnedAttemptAsync(attemptId, cancellationToken);
        var now = time.GetUtcNow();
        if (attempt.Status != ExamAttemptStatus.Active || now >= attempt.DeadlineAt ||
            attempt.Enrollment.Status != ExamEnrollmentStatus.Registered || attempt.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Open)
        {
            throw new ExamRoomOperationException(ExamRoomOperationError.Conflict, "The attempt is no longer active.");
        }
        var state = await repository.GetStateAsync(attemptId, cancellationToken);
        if (state is null)
        {
            state = new ExamAttemptMonitoringState { AttemptId = attemptId, ClientSessionId = request.ClientSessionId };
            repository.Add(state);
        }
        if (state.ClientSessionId != request.ClientSessionId)
        {
            throw new ExamRoomOperationException(ExamRoomOperationError.Conflict, "Reuse the monitoring session established for this attempt.", "MONITORING_SESSION_CHANGED");
        }
        if (request.SequenceNumber > state.SequenceNumber)
        {
            var cameraFailed = request.CameraStatus is "DeviceUnavailable" or "PermissionDenied";
            var previousFailed = state.CameraStatus is "DeviceUnavailable" or "PermissionDenied";
            state.SequenceNumber = request.SequenceNumber;
            state.LastSeenAt = now;
            state.CameraStatus = request.CameraStatus;
            await repository.RecoverSignalAsync(attemptId, now, cancellationToken);
            if (cameraFailed && !previousFailed)
            {
                // The first heartbeat of a camera-loss episode opens one review.
                await ProctoringFlagWriter.ReportAsync(access, attemptId, "CAMERA_UNAVAILABLE",
                    Guid.NewGuid(), Math.Max(0, (long)(now - attempt.StartedAt).TotalMilliseconds), now, cancellationToken);
            }
            await repository.SaveAsync(cancellationToken);
        }
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return new(now, state.LastSeenAt, state.SequenceNumber);
    }

    private async Task<ExamAttempt> OwnedAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await access.GetAttemptAsync(attemptId, false, cancellationToken);
        if (attempt is null || actor.Role != "Student" || !actor.UserId.HasValue || actor.IsSystemAdministrator ||
            attempt.Enrollment.StudentId != actor.UserId || attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId != actor.UniversityId)
        {
            throw Missing();
        }
        return attempt;
    }

    public async Task<ExamMonitoringDto> GetAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await access.GetScheduleAsync(scheduleId, cancellationToken);
        if (schedule is null || !actor.UserId.HasValue || actor.IsSystemAdministrator ||
            schedule.ExamSubject.Subject.UniversityId != actor.UniversityId ||
            (actor.Role != "Examiner" && (actor.Role != "Lecturer" || !await access.IsAssignedAsync(scheduleId, actor.UserId.Value, cancellationToken))))
        {
            throw Missing();
        }
        var rows = await repository.ListAsync(scheduleId, cancellationToken);
        var counts = (await repository.AnswersAsync(scheduleId, cancellationToken))
            .Where(answer => HasAnswer(answer.Payload)).GroupBy(answer => answer.AttemptId)
            .ToDictionary(group => group.Key, group => group.Count());
        var now = time.GetUtcNow();
        return new(now, rows.Select(row =>
        {
            var status = row.AttemptStatus == "Active" && row.DeadlineAt <= now ? "Expired" : row.AttemptStatus;
            var connection = status == "Active" ? Connection(row.LastSeenAt, now) : "NotApplicable";
            return new ExamMonitoringStudent(row.EnrollmentId, row.StudentId, row.StudentCode, row.StudentName,
                row.SeatCode, row.AttendanceStatus, row.AttemptId, status, connection, row.LastSeenAt,
                connection == "Online" ? row.CameraStatus ?? "Unknown" : "Unknown", row.LastSeenAt,
                row.LastVerifiedVideoAt, row.AttemptId.HasValue ? counts.GetValueOrDefault(row.AttemptId.Value) : 0, row.TotalQuestionCount);
        }).ToList());
    }

    public static string Connection(DateTimeOffset? lastSeenAt, DateTimeOffset now)
    {
        if (!lastSeenAt.HasValue)
        {
            return "Unknown";
        }
        var age = now - lastSeenAt.Value;
        if (age >= TimeSpan.FromSeconds(90))
        {
            return "Offline";
        }
        return age >= TimeSpan.FromSeconds(45) ? "Stale" : "Online";
    }

    public static bool HasAnswer(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Name.Equals("text", StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(property.Value.GetString())) {
                return true;
            }
            if (property.Name.Equals("selectedOptionIds", StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.Array &&
                property.Value.GetArrayLength() > 0) {
                return true;
            }
        }
        return false;
    }
}
