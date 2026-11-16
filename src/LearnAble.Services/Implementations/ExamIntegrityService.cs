using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class ExamIntegrityService : IExamIntegrityService
{
    private readonly IExamIntegrityRepository _repository;
    private readonly IUniversityAccessContext _scope;
    private readonly TimeProvider _time;
    private readonly IIntegrityReviewQueryRepository? _queries;

    public ExamIntegrityService(IExamIntegrityRepository repository, IUniversityAccessContext scope, TimeProvider time, IIntegrityReviewQueryRepository? queries = null)
    {
        _repository = repository;
        _scope = scope;
        _time = time;
        _queries = queries;
    }

    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static void Require(bool condition, string code, string message, ExamIntegrityError error = ExamIntegrityError.Conflict)
    {
        if (!condition)
        {
            throw new ExamIntegrityException(error, code, message);
        }
    }

    private static ExamIntegrityException Missing()
    {
        return new(ExamIntegrityError.NotFound, "INTEGRITY_NOT_FOUND", "Exam integrity resource not found.");
    }

    private async Task AuthorizeSchedule(ExamSchedule schedule, CancellationToken cancellationToken)
    {
        if (!_scope.UserId.HasValue || _scope.IsSystemAdministrator || schedule.ExamSubject.Subject.UniversityId != _scope.UniversityId ||
            (_scope.Role != "Examiner" && (_scope.Role != "Lecturer" || !await _repository.IsAssignedAsync(schedule.ExamScheduleId, _scope.UserId.Value, cancellationToken))))
        {
            throw Missing();
        }
    }

    private async Task<ExamAttempt> Attempt(Guid attemptId, bool tracked, CancellationToken cancellationToken)
    {
        var attempt = await _repository.GetAttemptAsync(attemptId, tracked, cancellationToken) ?? throw Missing();
        await AuthorizeSchedule(attempt.Enrollment.ExamSchedule, cancellationToken);
        return attempt;
    }

    private static T Parse<T>(string value) where T : struct, Enum
    {
        Require(Enum.TryParse<T>(value, false, out var parsed) && Enum.IsDefined(parsed) && parsed.ToString() == value,
            "INVALID_INTEGRITY_VALUE", "Use a documented integrity status, report kind or decision.", ExamIntegrityError.InvalidRequest);
        return parsed;
    }

    private static string Reason(Guid operationId, string reason)
    {
        Require(operationId != Guid.Empty && !string.IsNullOrWhiteSpace(reason) && reason.Length <= 2000,
            "INVALID_INTEGRITY_REQUEST", "operationId and a reason of 1..2000 characters are required.", ExamIntegrityError.InvalidRequest);
        return reason.Trim();
    }

    private string Hash(object payload)
    {
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { actorId = _scope.UserId, payload }))).ToLowerInvariant();
    }

    private async Task<bool> Known(Guid attemptId, Guid operationId, string hash, CancellationToken cancellationToken)
    {
        var previous = await _repository.GetOperationAsync(attemptId, operationId, cancellationToken);
        if (previous is null)
        {
            return false;
        }
        Require(previous.RequestHash == hash, "INTEGRITY_OPERATION_REUSED", "This operationId was used with different data.");
        return true;
    }

    private async Task Mutable(ExamAttempt attempt, CancellationToken cancellationToken)
    {
        Require(!attempt.Enrollment.ExamSchedule.ResultsReleasedAt.HasValue, "RESULTS_RELEASED", "Released results are immutable.");
        Require(attempt.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Cancelled, "SCHEDULE_CANCELLED", "The exam schedule is cancelled.");
        Require(attempt.Enrollment.ExamSchedule.Status is ExamScheduleStatus.Open or ExamScheduleStatus.Closed &&
            attempt.Enrollment.ExamSchedule.OpenedAt.HasValue, "EXAM_NOT_OPENED", "Integrity reports require an opened exam schedule.");
        Require(!await _repository.HasResultAsync(attempt.AttemptId, cancellationToken), "GRADING_ALREADY_STARTED", "Integrity review must finish before grading starts.");
    }

    private void Record(ExamAttempt attempt, Guid operationId, ExamIntegrityEventType type, string reason, string hash,
        ExamIntegrityReportKind? kind = null, long? offset = null)
    {
        _repository.AddEvent(new ExamAttemptIntegrityEvent
        {
            AttemptId = attempt.AttemptId,
            ActorId = _scope.UserId!.Value,
            OperationId = operationId,
            EventType = type,
            ReportKind = kind,
            Reason = reason,
            AttemptOffsetMs = offset,
            CreatedAt = Now(),
            RequestHash = hash
        });
        _repository.AddAudit(new AuditLog
        {
            ActorId = _scope.UserId!.Value,
            EntityType = "ExamAttemptIntegrityReview",
            EntityId = attempt.AttemptId,
            Action = "ExamIntegrity" + type,
            OccurredAt = Now(),
            Changes = JsonSerializer.Serialize(new
            {
                universityId = _scope.UniversityId,
                scheduleId = attempt.Enrollment.ExamScheduleId,
                operationId,
                status = attempt.IntegrityReview!.Status.ToString(),
                reason
            })
        });
        attempt.Enrollment.ExamSchedule.ResultsRevision = Guid.NewGuid();
    }

    private async Task<ExamIntegrityReviewDto> Map(ExamAttempt attempt, int page, int size, CancellationToken cancellationToken)
    {
        var review = attempt.IntegrityReview;
        var incidents = _queries is null ? new List<ExamAttemptSignalIncident>() : await _queries.IncidentsAsync(attempt.AttemptId, cancellationToken);
        var now = Now();
        var evidence = incidents.Select(item => new SignalIncidentDto(item.IncidentId, item.LastSeenAt, item.DetectedAt,
            item.RecoveredAt, item.EndedAt, item.RecoveredAt.HasValue ? "Recovered" : item.EndedAt.HasValue ? "EndedWithAttempt" : "Ongoing",
            Math.Max(0, (long)((item.RecoveredAt ?? item.EndedAt ?? now) - item.LastSeenAt).TotalMilliseconds), item.IntegrityEventId,
            Math.Max(0, (long)(item.LastSeenAt - attempt.StartedAt).TotalMilliseconds),
            Math.Max(0, (long)((item.RecoveredAt ?? item.EndedAt ?? now) - attempt.StartedAt).TotalMilliseconds))).ToList();
        var events = await _repository.GetEventsAsync(attempt.AttemptId, page, size, cancellationToken);
        return new(attempt.AttemptId, attempt.Enrollment.ExamScheduleId, review?.Status.ToString() ?? "None", review?.Revision ?? Guid.Empty,
            review?.CreatedAt, review?.UpdatedAt, review?.ResolvedAt, review?.ResolvedBy, review?.DecisionReason,
            new PagedResult<ExamIntegrityEventDto>
            {
                PageNumber = page,
                PageSize = size,
                TotalCount = events.TotalCount,
                Items = events.Items.Select(entry => new ExamIntegrityEventDto(entry.EventId, entry.ActorId, entry.OperationId,
                    entry.EventType.ToString(), entry.ReportKind?.ToString(), entry.Reason, entry.AttemptOffsetMs, entry.CreatedAt, entry.Source, entry.ReasonCode, entry.Actor?.FullName, entry.Actor?.Role.ToString())).ToList()
            }, evidence);
    }

    private static void Page(int page, int size)
    {
        Require(page is >= 1 and <= 10000 && size is >= 1 and <= 100, "INVALID_PAGE", "Use page >= 1 and pageSize 1..100.", ExamIntegrityError.InvalidRequest);
    }

    private static async Task<T> Run<T>(Func<Task<T>> operation)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await operation());
        return result;
    }

    public Task<ExamIntegrityReviewDto> GetAsync(Guid attemptId, int page, int pageSize, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            Page(page, pageSize);
            return await Map(await Attempt(attemptId, false, cancellationToken), page, pageSize, cancellationToken);
        });
    }

    public Task<PagedResult<ExamIntegrityListItemDto>> ListAsync(Guid scheduleId, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            Page(page, pageSize);
            var schedule = await _repository.GetScheduleAsync(scheduleId, cancellationToken) ?? throw Missing();
            await AuthorizeSchedule(schedule, cancellationToken);
            ExamIntegrityStatus? filter = status is null ? null : Parse<ExamIntegrityStatus>(status);
            var result = await _repository.ListAsync(scheduleId, filter, page, pageSize, cancellationToken);
            return new PagedResult<ExamIntegrityListItemDto>
            {
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = result.TotalCount,
                Items = result.Items.Select(review => new ExamIntegrityListItemDto(review.AttemptId, review.Attempt.Enrollment.StudentId,
                    review.Attempt.Enrollment.Student.AppUser.UserCode, review.Attempt.Enrollment.Student.AppUser.FullName,
                    review.Status.ToString(), review.Revision, review.UpdatedAt, review.ResolvedAt, review.ResolvedBy)).ToList()
            };
        });
    }

    public Task<ExamIntegrityReviewDto> ReportAsync(Guid attemptId, ReportExamIntegrityRequest request, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            var reason = Reason(request.OperationId, request.Reason);
            var kind = Parse<ExamIntegrityReportKind>(request.ReportKind);
            var hash = Hash(new { action = "Report", kind, reason, request.AttemptOffsetMs });
            var initial = await Attempt(attemptId, false, cancellationToken);
            await using var transaction = await _repository.BeginWriteAsync(initial.Enrollment.ExamScheduleId, attemptId, cancellationToken);
            var attempt = await Attempt(attemptId, true, cancellationToken);
            if (await Known(attemptId, request.OperationId, hash, cancellationToken))
            {
                return await Map(attempt, 1, 20, cancellationToken);
            }
            await Mutable(attempt, cancellationToken);
            Require((attempt.Status is ExamAttemptStatus.Active or ExamAttemptStatus.Submitted) && attempt.Enrollment.Status == ExamEnrollmentStatus.Registered,
                "ATTEMPT_UNAVAILABLE", "Only active or submitted exam attempts can be reported.");
            Require(attempt.IntegrityReview?.Status != ExamIntegrityStatus.Invalidated, "ATTEMPT_INVALIDATED", "This attempt was invalidated.");
            var end = attempt.SubmittedAt ?? attempt.DeadlineAt;
            if (Now() < end)
            {
                end = Now();
            }
            Require(!request.AttemptOffsetMs.HasValue || (request.AttemptOffsetMs >= 0 && request.AttemptOffsetMs <= (end - attempt.StartedAt).TotalMilliseconds + 2000),
                "INVALID_INCIDENT_TIME", "The reported offset must fall within the exam attempt.", ExamIntegrityError.InvalidRequest);
            Require(await _repository.CountEventsAsync(attemptId, cancellationToken) < 1000, "INTEGRITY_REPORT_LIMIT", "This attempt has reached its incident-history limit.");
            var review = attempt.IntegrityReview;
            if (review is null)
            {
                review = new ExamAttemptIntegrityReview { AttemptId = attemptId, UniversityId = _scope.UniversityId!.Value, CreatedAt = Now() };
                attempt.IntegrityReview = review;
                _repository.AddReview(review);
            }
            review.Status = ExamIntegrityStatus.PendingReview;
            review.ResolvedAt = null;
            review.ResolvedBy = null;
            review.DecisionReason = null;
            review.UpdatedAt = Now();
            review.Revision = Guid.NewGuid();
            Record(attempt, request.OperationId, ExamIntegrityEventType.Reported, reason, hash, kind, request.AttemptOffsetMs);
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return await Map(attempt, 1, 20, cancellationToken);
        });
    }

    public Task<ExamIntegrityReviewDto> ResolveAsync(Guid attemptId, Guid expectedRevision, ResolveExamIntegrityRequest request, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            Require(_scope.Role == "Examiner", "INTEGRITY_FORBIDDEN", "Only an Examiner can resolve integrity reports.", ExamIntegrityError.Forbidden);
            var reason = Reason(request.OperationId, request.Reason);
            Require(request.Decision is "Dismissed" or "Invalidated", "INVALID_INTEGRITY_DECISION", "Choose Dismissed or Invalidated.", ExamIntegrityError.InvalidRequest);
            var hash = Hash(new { action = "Resolve", request.Decision, reason });
            var initial = await Attempt(attemptId, false, cancellationToken);
            await using var transaction = await _repository.BeginWriteAsync(initial.Enrollment.ExamScheduleId, attemptId, cancellationToken);
            var attempt = await Attempt(attemptId, true, cancellationToken);
            if (await Known(attemptId, request.OperationId, hash, cancellationToken))
            {
                return await Map(attempt, 1, 20, cancellationToken);
            }
            await Mutable(attempt, cancellationToken);
            var review = attempt.IntegrityReview ?? throw Missing();
            Require(review.Revision == expectedRevision, "INTEGRITY_CHANGED", "The incident history changed. Reload before deciding.", ExamIntegrityError.PreconditionFailed);
            Require(review.Status == ExamIntegrityStatus.PendingReview, "INTEGRITY_ALREADY_RESOLVED", "There is no pending report to resolve.");
            review.Status = Parse<ExamIntegrityStatus>(request.Decision);
            review.ResolvedAt = Now();
            review.ResolvedBy = _scope.UserId;
            review.DecisionReason = reason;
            review.UpdatedAt = Now();
            review.Revision = Guid.NewGuid();
            if (review.Status == ExamIntegrityStatus.Invalidated && attempt.Status == ExamAttemptStatus.Active)
            {
                // Submitted answers/receipts are immutable; an active attempt instead closes at the decision time.
                attempt.Status = ExamAttemptStatus.Cancelled;
                attempt.FinalizedAt = Now();
            }
            Record(attempt, request.OperationId, Parse<ExamIntegrityEventType>(request.Decision), reason, hash);
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return await Map(attempt, 1, 20, cancellationToken);
        });
    }
}
