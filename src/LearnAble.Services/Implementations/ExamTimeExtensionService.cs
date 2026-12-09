using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamTimeExtensionService : IExamTimeExtensionService
{
    private readonly IExamTimeExtensionRepository _repository;
    private readonly IExamAttemptRepository _attempts;
    private readonly IUniversityAccessContext _scope;
    private readonly TimeProvider _time;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record ExtensionAudit(Guid UniversityId, int AdditionalMinutes, string Reason, ExamTimeExtensionOperationDto Operation);

    public ExamTimeExtensionService(IExamTimeExtensionRepository repository, IExamAttemptRepository attempts, IUniversityAccessContext scope, TimeProvider time)
    {
        _repository = repository;
        _attempts = attempts;
        _scope = scope;
        _time = time;
    }

    public Task<ExamTimeExtensionStateDto> GetAsync(Guid attemptId, Guid actorId, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, ct);
        var attempt = Found(await _repository.GetAttemptAsync(attemptId, false, ct));
        return State(attempt, Now());
    });

    public Task<ExamTimeExtensionResultDto> ExtendAsync(Guid attemptId, Guid actorId, Guid expectedRevision, ExtendExamTimeRequest request, CancellationToken ct)
    {
        return Run(async () =>
        {
            var actor = await Actor(actorId, ct);
            Require(request.OperationId != Guid.Empty && request.AdditionalMinutes is > 0 and <= 1440 &&
                !string.IsNullOrWhiteSpace(request.Reason) && request.Reason.Length <= 4000,
                ExamTimeExtensionError.InvalidRequest, "INVALID_EXTENSION", "Supply a unique operationId, 1..1440 additional minutes and a reason up to 4000 characters.");
            var reason = request.Reason.Trim();
            Found(await _repository.GetAttemptAsync(attemptId, false, ct));
            await using var transaction = await _attempts.BeginAttemptAsync(attemptId, ct);
            var attempt = Found(await _repository.GetAttemptAsync(attemptId, true, ct));
            var known = await _repository.GetOperationAsync(request.OperationId, actor.UniversityId!.Value, ct);
            if (known is not null)
            {
                Require(known.Action == "ExtendExamAttemptTime" && known.EntityType == "ExamAttempt" && known.EntityId == attemptId && known.ActorId == actorId,
                    ExamTimeExtensionError.Conflict, "OPERATION_ID_REUSED", "This operationId was used for a different request.");
                var previous = JsonSerializer.Deserialize<ExtensionAudit>(known.Changes, Json)!;
                Require(previous.AdditionalMinutes == request.AdditionalMinutes && previous.Reason == reason,
                    ExamTimeExtensionError.Conflict, "OPERATION_ID_REUSED", "This operationId was used for a different request.");
                var replay = new ExamTimeExtensionResultDto(previous.Operation, State(attempt, Now()));
                if (transaction is not null) await transaction.CommitAsync(ct);
                return replay;
            }
            Require(expectedRevision == Revision(attempt), ExamTimeExtensionError.PreconditionFailed, "ATTEMPT_CHANGED", "Attempt timing changed. Reload and retry.");
            var now = Now();
            Require(attempt.Status == ExamAttemptStatus.Active, ExamTimeExtensionError.Conflict, "ATTEMPT_NOT_ACTIVE", "Only an Active attempt can be extended.");
            Require(now < attempt.DeadlineAt, ExamTimeExtensionError.Conflict, "DEADLINE_PASSED", "The attempt deadline has passed; a finished attempt cannot be reopened.");
            Require(Eligible(attempt), ExamTimeExtensionError.Conflict, "ATTEMPT_NOT_EXTENDABLE", "Schedule/student/enrollment is not active or timing data is inconsistent.");
            var state = State(attempt, now);
            Require(request.AdditionalMinutes <= state.MaxAdditionalMinutes, ExamTimeExtensionError.Conflict, "EXTENSION_EXCEEDS_LIMIT", "The new deadline must fit the shift and the total extra time must not exceed 1440 minutes.");
            var before = attempt.DeadlineAt;
            attempt.ExtraTimeMinutes += request.AdditionalMinutes;
            attempt.Enrollment.ExtraTimeMinutes += request.AdditionalMinutes;
            attempt.DeadlineAt = before.AddMinutes(request.AdditionalMinutes);
            var operation = new ExamTimeExtensionOperationDto(request.OperationId, attemptId, request.AdditionalMinutes,
                before, attempt.DeadlineAt, attempt.ExtraTimeMinutes, now, actorId, reason);
            _repository.AddAudit(new AuditLog
            {
                Id = request.OperationId, ActorId = actorId, Action = "ExtendExamAttemptTime", EntityType = "ExamAttempt", EntityId = attemptId,
                OccurredAt = now, Changes = JsonSerializer.Serialize(new ExtensionAudit(actor.UniversityId!.Value, request.AdditionalMinutes, reason, operation), Json)
            });
            await _repository.SaveAsync(ct);
            var result = new ExamTimeExtensionResultDto(operation, State(attempt, Now()));
            if (transaction is not null) await transaction.CommitAsync(ct);
            return result;
        });
    }

    private async Task<AppUser> Actor(Guid id, CancellationToken ct)
    {
        var actor = await _repository.GetActorAsync(id, ct);
        Require(actor is not null && actor.UserId == _scope.UserId && actor.Role == UserRole.Examiner && actor.Status == UserStatus.Active &&
            !_scope.IsSystemAdministrator && actor.UniversityId == _scope.UniversityId,
            ExamTimeExtensionError.Forbidden, "FORBIDDEN", "An active Examiner in this university is required.");
        return actor!;
    }
    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }
    private static ExamAttempt Found(ExamAttempt? attempt) => attempt ?? throw new ExamTimeExtensionException(ExamTimeExtensionError.NotFound, "ATTEMPT_NOT_FOUND", "Attempt not found in this university.");
    private static void Require(bool condition, ExamTimeExtensionError error, string code, string message)
    {
        if (!condition) throw new ExamTimeExtensionException(error, code, message);
    }
    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await action());
        return result;
    }
}
