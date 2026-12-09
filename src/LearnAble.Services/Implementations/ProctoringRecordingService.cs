using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ProctoringRecordingService : IProctoringRecordingService
{
    private readonly IProctoringRecordingRepository _repository;
    private readonly IProctoringRecordingStorage _storage;
    private readonly IProctoringMediaVerifier _verifier;
    private readonly IUniversityAccessContext _scope;
    private readonly ProctoringSettings _settings;
    private readonly ProctoringStorageSettings _storageSettings;
    private readonly TimeProvider _time;

    public ProctoringRecordingService(IProctoringRecordingRepository repository, IProctoringRecordingStorage storage,
        IProctoringMediaVerifier verifier, IUniversityAccessContext scope, IOptions<ProctoringSettings> settings,
        IOptions<ProctoringStorageSettings> storageSettings, TimeProvider time)
    {
        _repository = repository;
        _storage = storage;
        _verifier = verifier;
        _scope = scope;
        _settings = settings.Value;
        _storageSettings = storageSettings.Value;
        _time = time;
    }

    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private void Enabled()
    {
        Require(_settings.Enabled, "RECORDING_DISABLED", "Camera recording is disabled on this server.", ProctoringError.Unavailable);
    }

    private static void Require(bool condition, string code, string message, ProctoringError error = ProctoringError.Conflict)
    {
        if (!condition)
        {
            throw new ProctoringException(error, code, message);
        }
    }

    private static ProctoringException Missing()
    {
        return new ProctoringException(ProctoringError.NotFound, "RECORDING_NOT_FOUND", "Recording resource not found.");
    }

    private async Task<ExamAttempt> AuthorizeAttemptAsync(Guid attemptId, bool writing, bool playback, CancellationToken cancellationToken)
    {
        var attempt = await _repository.GetAttemptAsync(attemptId, cancellationToken) ?? throw Missing();
        if (_scope.UserId is not Guid userId || _scope.IsSystemAdministrator ||
            attempt.Enrollment.Student.AppUser.UniversityId != _scope.UniversityId)
        {
            throw Missing();
        }
        if (_scope.Role == "Student")
        {
            if (attempt.Enrollment.StudentId != userId)
            {
                throw Missing();
            }
            Require(!playback, "PLAYBACK_FORBIDDEN", "Recording playback is reserved for authorized exam personnel.", ProctoringError.Forbidden);
            Require(attempt.Enrollment.Student.AppUser.Status == UserStatus.Active,
                "ACCOUNT_INACTIVE", "An active Student account is required.", ProctoringError.Forbidden);
        }
        else
        {
            Require(!writing, "RECORDING_FORBIDDEN", "Only the owning Student can upload recordings.", ProctoringError.Forbidden);
            if (_scope.Role != "Examiner" && (_scope.Role != "Lecturer" ||
                !await _repository.IsAssignedInvigilatorAsync(attempt.Enrollment.ExamScheduleId, userId, cancellationToken)))
            {
                throw Missing();
            }
        }
        return attempt;
    }

    private async Task<(ProctoringRecording Recording, ExamAttempt Attempt)> AuthorizeRecordingAsync(
        Guid recordingId, bool writing, bool playback, CancellationToken cancellationToken)
    {
        var recording = await _repository.GetRecordingAsync(recordingId, cancellationToken) ?? throw Missing();
        var attempt = await AuthorizeAttemptAsync(recording.AttemptId, writing, playback, cancellationToken);
        return (recording, attempt);
    }

    internal static DateTimeOffset UploadDeadline(ExamAttempt attempt)
    {
        var end = attempt.SubmittedAt.HasValue && attempt.SubmittedAt.Value < attempt.DeadlineAt
            ? attempt.SubmittedAt.Value : attempt.DeadlineAt;
        if (attempt.Status == ExamAttemptStatus.Cancelled && attempt.FinalizedAt.HasValue && attempt.FinalizedAt.Value < end)
        {
            end = attempt.FinalizedAt.Value;
        }
        return end.AddSeconds(attempt.RecordingUploadGraceSeconds);
    }

    private void RequireUploadWindow(ProctoringRecording recording, ExamAttempt attempt)
    {
        Require(recording.Status != ProctoringRecordingStatus.Deleted && Now() < recording.ExpiresAt,
            "RECORDING_EXPIRED", "The recording has expired.", ProctoringError.Gone);
        Require(Now() < UploadDeadline(attempt), "UPLOAD_WINDOW_CLOSED", "The post-exam upload window has closed.");
        Require(attempt.Enrollment.Status == ExamEnrollmentStatus.Registered &&
            attempt.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Cancelled,
            "RECORDING_NOT_ALLOWED", "The exam enrollment or schedule was cancelled.");
    }

    private void Audit(ExamAttempt attempt, Guid entityId, string action, object details)
    {
        _repository.AddAudit(new AuditLog
        {
            ActorId = _scope.UserId!.Value,
            EntityType = "ProctoringRecording",
            EntityId = entityId,
            Action = action,
            OccurredAt = Now(),
            Changes = JsonSerializer.Serialize(new
            {
                universityId = attempt.Enrollment.Student.AppUser.UniversityId,
                attemptId = attempt.AttemptId,
                details
            })
        });
    }

    private static ProctoringSegmentDto MapSegment(ProctoringRecordingSegment segment)
    {
        return new(segment.SequenceNumber, segment.Status.ToString(), segment.ContentType, segment.ExpectedSizeBytes,
            segment.VerifiedSizeBytes, segment.StartedOffsetMs, segment.DurationMs, segment.VerifiedDurationMs,
            segment.VerifiedAt, segment.FailureCode, segment.Status == ProctoringSegmentStatus.Ready);
    }

    private async Task<ProctoringRecordingDto> MapAsync(ProctoringRecording recording, ExamAttempt attempt, int page, int pageSize, CancellationToken cancellationToken)
    {
        Require(page is >= 1 and <= 10000 && pageSize is >= 1 and <= 100,
            "INVALID_PAGINATION", "Use a positive page and pageSize 1..100.", ProctoringError.InvalidRequest);
        var segments = await _repository.GetSegmentsAsync(recording.RecordingId, cancellationToken);
        var status = EffectiveStatus(recording, attempt, segments, Now());
        var missing = MissingSequences(recording, segments);
        return new(recording.RecordingId, attempt.AttemptId, status.ToString(), recording.Revision, recording.StartedAt,
            recording.CompletedAt, recording.ExpiresAt, UploadDeadline(attempt), recording.LastSequenceNumber,
            _settings.SegmentDurationSeconds, _settings.UploadJitterMaxSeconds, _settings.MaxSegmentSizeBytes,
            _settings.MaxSegmentsPerRecording, attempt.RecordingPolicyVersion ?? "", new PagedResult<ProctoringSegmentDto>
            {
                Items = segments.Skip((page - 1) * pageSize).Take(pageSize).Select(MapSegment).ToList(),
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = segments.Count
            }, missing);
    }

    internal static List<int> MissingSequences(ProctoringRecording recording, List<ProctoringRecordingSegment> segments)
    {
        var last = recording.LastSequenceNumber ?? segments.Select(segment => segment.SequenceNumber).DefaultIfEmpty(0).Max();
        var ready = segments.Where(segment => segment.Status == ProctoringSegmentStatus.Ready).Select(segment => segment.SequenceNumber).ToHashSet();
        return Enumerable.Range(1, last).Where(number => !ready.Contains(number)).ToList();
    }

    internal static ProctoringRecordingStatus EffectiveStatus(ProctoringRecording recording, ExamAttempt attempt,
        List<ProctoringRecordingSegment> segments, DateTimeOffset now)
    {
        if (recording.Status == ProctoringRecordingStatus.Deleted)
        {
            return ProctoringRecordingStatus.Deleted;
        }
        if (recording.CompletedAt.HasValue && recording.LastSequenceNumber == 0)
        {
            return ProctoringRecordingStatus.Incomplete;
        }
        if (recording.CompletedAt.HasValue && recording.LastSequenceNumber > 0 && MissingSequences(recording, segments).Count == 0)
        {
            return ProctoringRecordingStatus.Ready;
        }
        if (now >= UploadDeadline(attempt))
        {
            return ProctoringRecordingStatus.Incomplete;
        }
        return recording.CompletedAt.HasValue ? ProctoringRecordingStatus.Finalizing : ProctoringRecordingStatus.Recording;
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await operation());
        return result;
    }

    public Task<ProctoringPolicyDto> GetPolicyAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(_scope.Role == "Student" && _scope.UserId.HasValue, "RECORDING_FORBIDDEN", "A Student account is required.", ProctoringError.Forbidden);
            var enrollment = await _repository.GetEnrollmentAsync(scheduleId, _scope.UserId!.Value, cancellationToken) ?? throw Missing();
            var attempt = await _repository.GetAttemptByEnrollmentAsync(enrollment.EnrollmentId, cancellationToken);
            var required = attempt?.RecordingRequired ?? (_settings.Enabled && enrollment.ExamSchedule.ExamSubject.CameraRequired);
            var version = attempt?.RecordingPolicyVersion ?? _settings.PolicyVersion;
            var days = attempt?.RecordingRetentionDays ?? (enrollment.ExamSchedule.ExamSubject.RecordingRetentionDays > 0
                ? enrollment.ExamSchedule.ExamSubject.RecordingRetentionDays : _settings.DefaultRetentionDays);
            return new ProctoringPolicyDto(_settings.Enabled || attempt?.RecordingRequired == true, required,
                (attempt?.RecordingCameraUnavailablePolicy ?? enrollment.ExamSchedule.ExamSubject.CameraUnavailablePolicy).ToString(),
                version, days, enrollment.RecordingConsentAt.HasValue && enrollment.ConsentPolicyVersion == version,
                attempt?.RecordingUploadGraceSeconds ?? _settings.UploadGraceSeconds, _settings.SegmentDurationSeconds,
                _settings.UploadJitterMaxSeconds, _settings.MaxSegmentSizeBytes);
        });
    }

    public Task<ProctoringConsentDto> ConsentAsync(Guid scheduleId, string policyVersion, bool accepted, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(_scope.Role == "Student" && _scope.UserId.HasValue, "RECORDING_FORBIDDEN", "A Student account is required.", ProctoringError.Forbidden);
            Require(accepted && !string.IsNullOrWhiteSpace(policyVersion) && policyVersion.Length <= 100, "INVALID_RECORDING_CONSENT", "Accept a valid recording policy version.", ProctoringError.InvalidRequest);
            await using var transaction = await _repository.BeginConsentAsync(cancellationToken);
            var enrollment = await _repository.GetEnrollmentAsync(scheduleId, _scope.UserId!.Value, cancellationToken) ?? throw Missing();
            Require(enrollment.Student.AppUser.UniversityId == _scope.UniversityId && enrollment.Student.AppUser.Status == UserStatus.Active,
                "RECORDING_FORBIDDEN", "An active Student in this university is required.", ProctoringError.Forbidden);
            var existingAttempt = await _repository.GetAttemptByEnrollmentAsync(enrollment.EnrollmentId, cancellationToken);
            if (existingAttempt is null)
            {
                Enabled();
            }
            var expectedPolicyVersion = existingAttempt?.RecordingPolicyVersion ?? _settings.PolicyVersion;
            Require(policyVersion == expectedPolicyVersion, "INVALID_RECORDING_CONSENT", "Accept the policy version returned by recording-policy.", ProctoringError.InvalidRequest);
            if (enrollment.RecordingConsentAt.HasValue && enrollment.ConsentPolicyVersion == policyVersion)
            {
                return new ProctoringConsentDto(scheduleId, enrollment.RecordingConsentAt.Value, policyVersion);
            }
            Require(existingAttempt is null, "CONSENT_LOCKED", "Recording consent cannot change after an attempt has started.");
            Require(enrollment.Status == ExamEnrollmentStatus.Registered && enrollment.ExamSchedule.ExamSubject.CameraRequired &&
                enrollment.ExamSchedule.Status is ExamScheduleStatus.Published or ExamScheduleStatus.Open,
                "RECORDING_NOT_ALLOWED", "Recording consent is unavailable for this exam schedule.");
            enrollment.RecordingConsentAt = Now();
            enrollment.ConsentPolicyVersion = policyVersion;
            _repository.AddAudit(new AuditLog
            {
                ActorId = _scope.UserId.Value,
                EntityType = "ExamEnrollment",
                EntityId = enrollment.EnrollmentId,
                Action = "AcceptRecordingConsent",
                OccurredAt = Now(),
                Changes = JsonSerializer.Serialize(new { universityId = _scope.UniversityId, scheduleId, policyVersion })
            });
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return new ProctoringConsentDto(scheduleId, enrollment.RecordingConsentAt.Value, policyVersion);
        });
    }

    public Task<ProctoringRecordingCreatedDto> CreateAsync(Guid attemptId, Guid clientRecordingId, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(clientRecordingId != Guid.Empty, "INVALID_CLIENT_RECORDING_ID", "clientRecordingId is required.", ProctoringError.InvalidRequest);
            await using var transaction = await _repository.BeginWriteAsync(attemptId, cancellationToken);
            var attempt = await AuthorizeAttemptAsync(attemptId, true, false, cancellationToken);
            Require(attempt.RecordingRequired && attempt.RecordingRetentionDays > 0,
                "RECORDING_NOT_ALLOWED", "Recording is not enabled for this attempt.");
            var recordings = await _repository.GetRecordingsAsync(attemptId, cancellationToken);
            var previous = recordings.SingleOrDefault(recording => recording.ClientRecordingId == clientRecordingId);
            if (previous is not null)
            {
                return new ProctoringRecordingCreatedDto(await MapAsync(previous, attempt, 1, 20, cancellationToken), false);
            }
            Require(attempt.Status == ExamAttemptStatus.Active && Now() < attempt.DeadlineAt,
                "ATTEMPT_FINALIZED", "New recording sessions can only start during an active attempt.");
            Require(attempt.Enrollment.RecordingConsentAt.HasValue && attempt.Enrollment.ConsentPolicyVersion == attempt.RecordingPolicyVersion,
                "RECORDING_CONSENT_REQUIRED", "Recording consent is required.");
            Require(recordings.Count < _settings.MaxRecordingsPerAttempt, "RECORDING_LIMIT_REACHED", "This attempt has reached its recording-session limit.");
            var recording = new ProctoringRecording
            {
                AttemptId = attemptId,
                UniversityId = attempt.Enrollment.Student.AppUser.UniversityId!.Value,
                ClientRecordingId = clientRecordingId,
                StorageBucket = _storageSettings.BucketName,
                StoragePrefix = _storageSettings.Prefix.Trim('/'),
                StartedAt = Now(),
                ExpiresAt = attempt.ShiftEndsAt.AddDays(attempt.RecordingRetentionDays)
            };
            _repository.AddRecording(recording);
            Audit(attempt, recording.RecordingId, "StartProctoringRecording", new { clientRecordingId });
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return new ProctoringRecordingCreatedDto(await MapAsync(recording, attempt, 1, 20, cancellationToken), true);
        });
    }

    public Task<ProctoringRecordingDto> GetAsync(Guid recordingId, int page, int pageSize, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var (recording, attempt) = await AuthorizeRecordingAsync(recordingId, false, false, cancellationToken);
            return await MapAsync(recording, attempt, page, pageSize, cancellationToken);
        });
    }

    public Task<PagedResult<ProctoringRecordingDto>> ListAsync(Guid attemptId, int page, int pageSize, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(page is >= 1 and <= 10000 && pageSize is >= 1 and <= 100, "INVALID_PAGINATION", "Use a positive page and pageSize 1..100.", ProctoringError.InvalidRequest);
            var attempt = await AuthorizeAttemptAsync(attemptId, false, false, cancellationToken);
            var recordings = await _repository.GetRecordingsAsync(attemptId, cancellationToken);
            var items = new List<ProctoringRecordingDto>();
            foreach (var recording in recordings.Skip((page - 1) * pageSize).Take(pageSize))
            {
                items.Add(await MapAsync(recording, attempt, 1, 20, cancellationToken));
            }
            return new PagedResult<ProctoringRecordingDto> { Items = items, PageNumber = page, PageSize = pageSize, TotalCount = recordings.Count };
        });
    }
}
