using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Mappings;
using ContractQuestionType = LearnAble.BE.Services.Enums.QuestionType;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAttemptService
{
    private const int HashVersion = 1;

    private sealed record SaveAcknowledgement(long AcceptedRevision, DateTimeOffset ServerSavedAt);

    // Option sets are order-insensitive; essay text is preserved exactly.
    private static AnswerPayloadDto Normalize(AnswerPayloadDto answer)
    {
        return answer with
        {
            SelectedOptionIds = answer.SelectedOptionIds?.OrderBy(x => x.ToString("D"), StringComparer.Ordinal).ToList()
        };
    }

    private static string Canonical(AnswerPayloadDto normalized)
    {
        return Write(normalized);
    }

    private static byte[] Hash(string canonical)
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
    }

    private static string SaveRequestText(AnswerOperationDto operation, string canonicalAnswer)
    {
        return $"v{HashVersion}|SaveAnswer|{operation.AttemptQuestionId:D}|{operation.BaseRevision}|{operation.Revision}|{canonicalAnswer}";
    }

    private static void RequireSameRequest(ExamOperation known, ExamOperationType type, Guid? questionId, byte[] hash)
    {
        Require(
            known.OperationType == type && known.ExamQuestionId == questionId && known.HashVersion == HashVersion && known.RequestHash.AsSpan().SequenceEqual(hash),
            ExamAttemptError.Conflict,
            "OPERATION_ID_REUSED",
            "This operation ID was already used for a different request."
        );
    }

    private async Task<bool> FinalizeIfDueAsync(AttemptState state, DateTimeOffset now, Guid actorId, WriteScope scope, CancellationToken token)
    {
        if (state.Attempt.Status != ExamAttemptStatus.Active || now < state.Attempt.DeadlineAt)
        {
            return false;
        }

        // Effective submission time is the deadline; only previously committed answers are included.
        await FinalizeAsync(state, ExamSubmissionReason.Deadline, state.Attempt.DeadlineAt, now, actorId, token);
        scope.MustCommit = true;
        return true;
    }

    private async Task ValidateAnswerAsync(AttemptQuestionSnapshot question, AnswerPayloadDto answer, CancellationToken token)
    {
        Require(answer.Kind == question.QuestionType.ToContract(), ExamAttemptError.InvalidRequest, "INVALID_ANSWER", "Answer kind does not match the question type.");
        if (answer.Kind == ContractQuestionType.Coding)
        {
            Require(answer.Text is null && answer.SelectedOptionIds is null &&
                Coding.CodingQuestionRules.IsValidSource(answer.LanguageCode, answer.SourceCode),
                ExamAttemptError.InvalidRequest, "INVALID_ANSWER", "Invalid Coding answer.");
            var snapshot = _snapshotReader is null ? Read<FrozenQuestion>(question.ContentSnapshot) :
                await _snapshotReader.ReadQuestionAsync(question.ContentSnapshot, question.ExamQuestionId, token);
            Require(Coding.CodingQuestionRules.Allows(snapshot.Coding, answer.LanguageCode),
                ExamAttemptError.InvalidRequest, "INVALID_ANSWER", "This runtime is not allowed for the question.");
            return;
        }

        Require(answer.SourceCode is null && answer.LanguageCode is null, ExamAttemptError.InvalidRequest, "INVALID_ANSWER", "Code is only supported for Coding questions.");
        if (answer.Kind == ContractQuestionType.Essay)
        {
            Require(
                answer.SelectedOptionIds is null && answer.Text is not null && answer.Text.Length <= MaxEssayLength,
                ExamAttemptError.InvalidRequest,
                "INVALID_ANSWER",
                $"An essay answer requires text of at most {MaxEssayLength} characters."
            );
            return;
        }

        var allowed = Read<List<Guid>>(question.OptionOrder).ToHashSet();
        var selected = answer.SelectedOptionIds;
        Require(
            answer.Text is null && selected is not null && selected.Distinct().Count() == selected.Count && selected.All(allowed.Contains)
                && (answer.Kind != ContractQuestionType.Single || selected.Count <= 1),
            ExamAttemptError.InvalidRequest,
            "INVALID_ANSWER",
            "Selected options are invalid for this question."
        );
    }

    private static void RequireRevision(AttemptState state, AnswerOperationDto operation)
    {
        Require(
            operation.BaseRevision >= 0 && operation.Revision == operation.BaseRevision + 1,
            ExamAttemptError.InvalidRequest,
            "VALIDATION_FAILED",
            "Revision must equal baseRevision + 1."
        );
        var current = state.Answers.TryGetValue(operation.AttemptQuestionId, out var answer) ? answer.Revision : 0;
        Require(operation.BaseRevision == current, ExamAttemptError.Conflict, "ANSWER_REVISION_CONFLICT", "Answer changed. Recover before retrying.");
    }

    private AttemptQuestionSnapshot FindQuestion(AttemptState state, Guid attemptQuestionId)
    {
        return state.Questions.GetValueOrDefault(attemptQuestionId) ?? throw NotFound("Question not found in this attempt.");
    }

    private void Apply(AttemptState state, AnswerOperationDto operation, string canonicalAnswer, byte[] hash, DateTimeOffset now)
    {
        if (state.Answers.TryGetValue(operation.AttemptQuestionId, out var answer))
        {
            answer.AnswerPayload = canonicalAnswer;
            answer.Revision = operation.Revision;
            answer.LastOperationId = operation.OperationId;
            answer.ServerSavedAt = now;
        }
        else
        {
            answer = new AttemptAnswer
            {
                AttemptId = state.Attempt.AttemptId,
                ExamQuestionId = operation.AttemptQuestionId,
                AnswerPayload = canonicalAnswer,
                Revision = operation.Revision,
                LastOperationId = operation.OperationId,
                ServerSavedAt = now
            };
            _attempts.AddAnswer(answer);
            state.Answers[operation.AttemptQuestionId] = answer;
        }

        _attempts.AddOperation(new ExamOperation
        {
            AttemptId = state.Attempt.AttemptId,
            OperationId = operation.OperationId,
            OperationType = ExamOperationType.SaveAnswer,
            ExamQuestionId = operation.AttemptQuestionId,
            RequestHash = hash,
            HashVersion = HashVersion,
            AcceptedRevision = operation.Revision,
            ResponsePayload = Write(new SaveAcknowledgement(operation.Revision, now)),
            ProcessedAt = now
        });
    }

    public async Task<SaveAnswerResultDto> SaveAnswerAsync(Guid attemptId, Guid studentId, AnswerOperationDto operation, CancellationToken cancellationToken)
    {
        var normalized = Normalize(operation.Answer);
        var canonical = Canonical(normalized);
        var hash = Hash(SaveRequestText(operation, canonical));
        await using var transaction = await _attempts.BeginAttemptAsync(attemptId, cancellationToken);
        return await CommitAsync(
            transaction,
            async scope =>
            {
                var attempt = await GetOwnedAsync(attemptId, studentId, cancellationToken);
                var state = await LoadStateAsync(attempt, cancellationToken);
                var now = Now();
                var finalized = await FinalizeIfDueAsync(state, now, studentId, scope, cancellationToken);
                var known = (await _attempts.GetOperationsAsync(attemptId, new[] { operation.OperationId }, cancellationToken)).SingleOrDefault();
                if (known is not null)
                {
                    // A retried, already accepted save keeps its original acknowledgement even after finalization.
                    RequireSameRequest(known, ExamOperationType.SaveAnswer, operation.AttemptQuestionId, hash);
                    var acknowledgement = Read<SaveAcknowledgement>(known.ResponsePayload);
                    return new SaveAnswerResultDto(
                        attemptId,
                        operation.AttemptQuestionId,
                        operation.OperationId,
                        acknowledgement.AcceptedRevision,
                        acknowledgement.ServerSavedAt,
                        now,
                        attempt.DeadlineAt,
                        attempt.Status.ToContract()
                    );
                }

                Require(!finalized, ExamAttemptError.Conflict, "DEADLINE_REACHED", "The exam deadline has passed. The attempt was submitted automatically.");
                Require(attempt.Status == ExamAttemptStatus.Active, ExamAttemptError.Conflict, "ATTEMPT_FINALIZED", "This attempt is no longer accepting answers.");
                await ValidateAnswerAsync(FindQuestion(state, operation.AttemptQuestionId), normalized, cancellationToken);
                RequireRevision(state, operation);
                Apply(state, operation, canonical, hash, now);
                return new SaveAnswerResultDto(attemptId, operation.AttemptQuestionId, operation.OperationId, operation.Revision, now, now, attempt.DeadlineAt, attempt.Status.ToContract());
            },
            cancellationToken
        );
    }
}
