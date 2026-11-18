using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAttemptService
{
    private const int DigestVersion = 1;

    private sealed record StoredSubmitOutcome(ExamReceiptDto Receipt, IReadOnlyList<FinalAnswerResultDto> FinalAnswerResults);

    private sealed record FinalAnswer(AnswerOperationDto Operation, AnswerPayloadDto Answer, string Canonical, byte[] Hash);

    private static string Sortable(Guid id)
    {
        return id.ToString("D");
    }

    private async Task<ExamReceiptDto> FinalizeAsync(AttemptState state, ExamSubmissionReason reason, DateTimeOffset submittedAt, DateTimeOffset now, Guid actorId, CancellationToken token)
    {
        var attempt = state.Attempt;
        foreach (var question in state.Questions.Values.Where(question => question.QuestionType == QuestionType.Coding))
        {
            var answer = state.Answers.GetValueOrDefault(question.ExamQuestionId);
            await _coding!.FinalizeAsync(attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId,
                attempt.Enrollment.StudentId, attempt.AttemptId, false, question.ExamQuestionId,
                answer is null ? null : Read<AnswerPayloadDto>(answer.AnswerPayload), answer?.Revision ?? 0, token);
        }
        // Manifest covers every frozen question; unanswered questions are revision 0.
        var manifest = state.Questions.Keys.OrderBy(Sortable, StringComparer.Ordinal).Select(id => (Id: id, Answer: state.Answers.GetValueOrDefault(id))).ToList();
        var digestText = new StringBuilder($"v{DigestVersion}");
        foreach (var (id, answer) in manifest)
        {
            var payload = answer is null ? "null" : Canonical(Normalize(Read<AnswerPayloadDto>(answer.AnswerPayload)));
            digestText.Append('\n').Append(Sortable(id)).Append('|').Append(answer?.Revision ?? 0).Append('|').Append(payload);
        }

        var receipt = new ExamReceiptDto(
            Guid.NewGuid(),
            attempt.AttemptId,
            LearnAble.BE.Services.Enums.ExamAttemptStatus.Submitted,
            reason.ToContract(),
            submittedAt,
            now,
            attempt.DeadlineAt,
            manifest.Select(x => new AnswerRevisionDto(x.Id, x.Answer?.Revision ?? 0)).ToList(),
            Convert.ToHexString(Hash(digestText.ToString())).ToLowerInvariant(),
            DigestVersion
        );
        attempt.Status = ExamAttemptStatus.Submitted;
        attempt.SubmissionReason = reason;
        attempt.SubmittedAt = submittedAt;
        attempt.FinalizedAt = now;
        attempt.ReceiptId = receipt.ReceiptId;
        attempt.ReceiptJson = Write(receipt);
        _attempts.AddAudit(new AuditLog
        {
            ActorId = actorId,
            Action = reason == ExamSubmissionReason.Deadline ? "FinalizeExamAttemptAtDeadline" : "SubmitExamAttempt",
            EntityType = "ExamAttempt",
            EntityId = attempt.AttemptId,
            OccurredAt = now,
            Changes = Write(new
            {
                universityId = attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId,
                examScheduleId = attempt.Enrollment.ExamScheduleId,
                receiptId = receipt.ReceiptId,
                reason = reason.ToString(),
                submittedAt,
                answerRevisions = receipt.AnswerRevisions,
                answerDigest = receipt.AnswerDigest
            })
        });
        return receipt;
    }

    private static string SubmitRequestText(IEnumerable<FinalAnswer> finals)
    {
        var text = new StringBuilder($"v{HashVersion}|Submit");
        foreach (var final in finals.OrderBy(x => Sortable(x.Operation.OperationId), StringComparer.Ordinal))
        {
            text.Append('\n').Append(Sortable(final.Operation.OperationId)).Append('|').Append(SaveRequestText(final.Operation, final.Canonical));
        }

        return text.ToString();
    }

    public async Task<SubmitAttemptResultDto> SubmitAsync(Guid attemptId, Guid studentId, SubmitAttemptRequest request, CancellationToken cancellationToken)
    {
        var finals = request.FinalAnswers.Select(x =>
        {
            var answer = Normalize(x.Answer);
            var canonical = Canonical(answer);
            return new FinalAnswer(x, answer, canonical, Hash(SaveRequestText(x, canonical)));
        }).ToList();
        var childIds = finals.Select(x => x.Operation.OperationId).ToList();
        Require(
            finals.Count <= MaxFinalAnswers && childIds.Distinct().Count() == childIds.Count && !childIds.Contains(request.OperationId)
                && finals.Select(x => x.Operation.AttemptQuestionId).Distinct().Count() == finals.Count,
            ExamAttemptError.InvalidRequest,
            "VALIDATION_FAILED",
            $"Final answers need distinct operation IDs, at most one per question and at most {MaxFinalAnswers} items."
        );
        var submitHash = Hash(SubmitRequestText(finals));
        await using var transaction = await _attempts.BeginAttemptAsync(attemptId, cancellationToken);
        return await CommitAsync(
            transaction,
            async scope =>
            {
                var attempt = await GetOwnedAsync(attemptId, studentId, cancellationToken);
                var state = await LoadStateAsync(attempt, cancellationToken);
                var now = Now();
                var dueFinalized = await FinalizeIfDueAsync(state, now, studentId, scope, cancellationToken);
                var known = (await _attempts.GetOperationsAsync(attemptId, childIds.Append(request.OperationId).ToList(), cancellationToken)).ToDictionary(x => x.OperationId);
                if (known.TryGetValue(request.OperationId, out var previous))
                {
                    RequireSameRequest(previous, ExamOperationType.Submit, null, submitHash);
                    var stored = Read<StoredSubmitOutcome>(previous.ResponsePayload);
                    return new SubmitAttemptResultDto(stored.Receipt, stored.FinalAnswerResults, now);
                }

                foreach (var final in finals.Where(x => known.ContainsKey(x.Operation.OperationId)))
                {
                    RequireSameRequest(known[final.Operation.OperationId], ExamOperationType.SaveAnswer, final.Operation.AttemptQuestionId, final.Hash);
                }

                Require(attempt.Status != ExamAttemptStatus.Cancelled, ExamAttemptError.Conflict, "ATTEMPT_FINALIZED", "This attempt was cancelled.");
                List<FinalAnswerResultDto> results;
                ExamReceiptDto receipt;
                if (attempt.Status == ExamAttemptStatus.Submitted)
                {
                    // Deadline or earlier submission: return the original receipt, never accept new edits.
                    var reason = dueFinalized ? "DEADLINE_REACHED" : "ATTEMPT_FINALIZED";
                    receipt = Read<ExamReceiptDto>(attempt.ReceiptJson!);
                    results = finals.Select(x => known.TryGetValue(x.Operation.OperationId, out var accepted)
                        ? new FinalAnswerResultDto(x.Operation.OperationId, FinalAnswerOutcome.AlreadyAccepted, accepted.AcceptedRevision, null)
                        : new FinalAnswerResultDto(x.Operation.OperationId, FinalAnswerOutcome.NotApplied, null, reason)).ToList();
                }
                else
                {
                    // Validate the whole batch before staging any answer; any failure rolls back everything.
                    var pending = finals.Where(x => !known.ContainsKey(x.Operation.OperationId)).ToList();
                    foreach (var final in pending)
                    {
                        await ValidateAnswerAsync(FindQuestion(state, final.Operation.AttemptQuestionId), final.Answer, cancellationToken);
                        RequireRevision(state, final.Operation);
                    }

                    foreach (var final in pending)
                    {
                        Apply(state, final.Operation, final.Canonical, final.Hash, now);
                    }

                    results = finals.Select(x => known.TryGetValue(x.Operation.OperationId, out var accepted)
                        ? new FinalAnswerResultDto(x.Operation.OperationId, FinalAnswerOutcome.AlreadyAccepted, accepted.AcceptedRevision, null)
                        : new FinalAnswerResultDto(x.Operation.OperationId, FinalAnswerOutcome.Accepted, x.Operation.Revision, null)).ToList();
                    receipt = await FinalizeAsync(state, ExamSubmissionReason.Student, now, now, studentId, cancellationToken);
                }

                _attempts.AddOperation(new ExamOperation
                {
                    AttemptId = attemptId,
                    OperationId = request.OperationId,
                    OperationType = ExamOperationType.Submit,
                    RequestHash = submitHash,
                    HashVersion = HashVersion,
                    ResponsePayload = Write(new StoredSubmitOutcome(receipt, results)),
                    ProcessedAt = now
                });
                return new SubmitAttemptResultDto(receipt, results, now);
            },
            cancellationToken
        );
    }
}
