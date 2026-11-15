using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamActivityService : IExamActivityService
{
    private readonly IExamActivityRepository _repository;
    private readonly IUniversityAccessContext _scope;
    private readonly ExamActivitySettings _settings;
    private readonly TimeProvider _time;

    public ExamActivityService(IExamActivityRepository repository,
        IUniversityAccessContext scope, IOptions<ExamActivitySettings> settings, TimeProvider time)
    {
        _repository = repository;
        _scope = scope;
        _settings = settings.Value;
        _time = time;
    }

    private static DateTimeOffset Normalize(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % 10));
    }

    private DateTimeOffset Now()
    {
        return Normalize(_time.GetUtcNow());
    }

    private static void Require(bool condition, string code, string message, ExamActivityError error = ExamActivityError.Conflict)
    {
        if (!condition)
        {
            throw new ExamActivityException(error, code, message);
        }
    }

    private static ExamActivityException Missing()
    {
        return new(ExamActivityError.NotFound, "ACTIVITY_NOT_FOUND", "Exam activity resource not found.");
    }

    private async Task<ExamAttempt> AuthorizeAsync(Guid attemptId, bool writing, CancellationToken cancellationToken)
    {
        var attempt = await _repository.GetAttemptAsync(attemptId, cancellationToken) ?? throw Missing();
        if (_scope.IsSystemAdministrator || !_scope.UserId.HasValue ||
            attempt.Enrollment.Student.AppUser.UniversityId != _scope.UniversityId)
        {
            throw Missing();
        }
        if (writing)
        {
            if (_scope.Role != "Student" || attempt.Enrollment.StudentId != _scope.UserId)
            {
                throw Missing();
            }
            Require(attempt.Enrollment.Student.AppUser.Status == UserStatus.Active,
                "ACCOUNT_INACTIVE", "An active Student account is required.", ExamActivityError.Forbidden);
        }
        else
        {
            if (_scope.Role != "Examiner" && (_scope.Role != "Lecturer" ||
                !await _repository.IsAssignedInvigilatorAsync(attempt.Enrollment.ExamScheduleId, _scope.UserId.Value, cancellationToken)))
            {
                throw Missing();
            }
        }
        if (attempt.ActivityLoggingEnabled)
        {
            Require(Now() < attempt.ShiftEndsAt.AddDays(attempt.ActivityRetentionDays),
                "ACTIVITY_EXPIRED", "Exam activity retention has expired.", ExamActivityError.Gone);
        }
        return attempt;
    }

    private static DateTimeOffset CaptureEnd(ExamAttempt attempt)
    {
        var end = attempt.SubmittedAt.HasValue && attempt.SubmittedAt.Value < attempt.DeadlineAt
            ? attempt.SubmittedAt.Value : attempt.DeadlineAt;
        if (attempt.Status == ExamAttemptStatus.Cancelled && attempt.FinalizedAt.HasValue && attempt.FinalizedAt.Value < end)
        {
            end = attempt.FinalizedAt.Value;
        }
        return end;
    }

    private static DateTimeOffset UploadDeadline(ExamAttempt attempt)
    {
        return CaptureEnd(attempt).AddSeconds(attempt.ActivityUploadGraceSeconds);
    }

    private void UploadAllowed(ExamAttempt attempt)
    {
        Require(attempt.ActivityLoggingEnabled && attempt.ActivityRetentionDays > 0,
            "ACTIVITY_NOT_ENABLED", "Activity logging was not enabled when this attempt started.");
        Require(attempt.Enrollment.ActivityConsentAt.HasValue && attempt.Enrollment.ActivityPolicyVersion == attempt.ActivityPolicyVersion,
            "ACTIVITY_CONSENT_REQUIRED", "Activity consent is required.");
        Require(attempt.Enrollment.Status == ExamEnrollmentStatus.Registered && attempt.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Cancelled,
            "ACTIVITY_NOT_ALLOWED", "The enrollment or exam schedule was cancelled.");
        Require(Now() < UploadDeadline(attempt), "ACTIVITY_UPLOAD_WINDOW_CLOSED", "The activity upload window has closed.");
    }

    private void Audit(Guid entityId, string action, Guid? attemptId = null, string? policyVersion = null)
    {
        _repository.AddAudit(new AuditLog
        {
            ActorId = _scope.UserId!.Value,
            EntityType = "ExamActivity",
            EntityId = entityId,
            Action = action,
            OccurredAt = Now(),
            Changes = JsonSerializer.Serialize(new { universityId = _scope.UniversityId, attemptId, policyVersion })
        });
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await operation());
        return result;
    }

    public Task<ActivityPolicyDto> GetPolicyAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(_scope.Role == "Student" && _scope.UserId.HasValue, "ACTIVITY_FORBIDDEN", "A Student account is required.", ExamActivityError.Forbidden);
            var enrollment = await _repository.GetEnrollmentAsync(scheduleId, _scope.UserId!.Value, cancellationToken) ?? throw Missing();
            var attempt = await _repository.GetAttemptByEnrollmentAsync(enrollment.EnrollmentId, cancellationToken);
            var enabled = attempt?.ActivityLoggingEnabled ?? _settings.Enabled;
            var version = attempt is null ? _settings.PolicyVersion : attempt.ActivityPolicyVersion ?? "";
            return new ActivityPolicyDto(enabled, version, attempt?.ActivityRetentionDays ?? _settings.RetentionDays,
                enrollment.ActivityConsentAt.HasValue && enrollment.ActivityPolicyVersion == version,
                attempt?.ActivityUploadGraceSeconds ?? _settings.UploadGraceSeconds, 100, 2048, 5, 5, ExamActivityEventCodes.All);
        });
    }

    public Task<ActivityConsentDto> ConsentAsync(Guid scheduleId, string policyVersion, bool accepted, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(_scope.Role == "Student" && _scope.UserId.HasValue, "ACTIVITY_FORBIDDEN", "A Student account is required.", ExamActivityError.Forbidden);
            Require(accepted && !string.IsNullOrWhiteSpace(policyVersion) && policyVersion.Length <= 100,
                "INVALID_ACTIVITY_CONSENT", "Accept a valid activity policy version.", ExamActivityError.InvalidRequest);
            await using var transaction = await _repository.BeginConsentAsync(cancellationToken);
            var enrollment = await _repository.GetEnrollmentAsync(scheduleId, _scope.UserId!.Value, cancellationToken) ?? throw Missing();
            Require(enrollment.Student.AppUser.UniversityId == _scope.UniversityId && enrollment.Student.AppUser.Status == UserStatus.Active,
                "ACTIVITY_FORBIDDEN", "An active Student in this university is required.", ExamActivityError.Forbidden);
            var attempt = await _repository.GetAttemptByEnrollmentAsync(enrollment.EnrollmentId, cancellationToken);
            Require(attempt is not null || _settings.Enabled, "ACTIVITY_DISABLED", "Activity logging is disabled.", ExamActivityError.Unavailable);
            Require(policyVersion == (attempt is null ? _settings.PolicyVersion : attempt.ActivityPolicyVersion),
                "INVALID_ACTIVITY_CONSENT", "Accept the version returned by activity-policy.", ExamActivityError.InvalidRequest);
            if (enrollment.ActivityConsentAt.HasValue && enrollment.ActivityPolicyVersion == policyVersion)
            {
                return new ActivityConsentDto(scheduleId, enrollment.ActivityConsentAt.Value, policyVersion);
            }
            Require(attempt is null, "ACTIVITY_CONSENT_LOCKED", "Consent cannot change after an attempt starts.");
            Require(enrollment.Status == ExamEnrollmentStatus.Registered && enrollment.ExamSchedule.Status is ExamScheduleStatus.Published or ExamScheduleStatus.Open,
                "ACTIVITY_NOT_ALLOWED", "Activity consent is unavailable for this schedule.");
            enrollment.ActivityConsentAt = Now();
            enrollment.ActivityPolicyVersion = policyVersion;
            Audit(enrollment.EnrollmentId, "AcceptActivityConsent", policyVersion: policyVersion);
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return new ActivityConsentDto(scheduleId, enrollment.ActivityConsentAt.Value, policyVersion);
        });
    }
}
