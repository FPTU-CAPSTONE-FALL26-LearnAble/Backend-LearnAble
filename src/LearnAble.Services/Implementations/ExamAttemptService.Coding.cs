using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamAttemptService
{
    public async Task<CodingJobDto> EnqueueCodeAsync(Guid attemptId, Guid questionId, Guid studentId,
        Guid operationId, long expectedRevision, bool run, CancellationToken token)
    {
        await using var transaction = await _attempts.BeginAttemptAsync(attemptId, token);
        return await CommitAsync(transaction, async scope =>
        {
            var attempt = await GetOwnedAsync(attemptId, studentId, token);
            var state = await LoadStateAsync(attempt, token);
            var now = Now();
            var question = FindQuestion(state, questionId);
            Require(question.QuestionType == QuestionType.Coding, ExamAttemptError.InvalidRequest,
                "INVALID_ANSWER", "Select a Coding question.");
            await FinalizeIfDueAsync(state, now, studentId, scope, token);
            var answer = state.Answers.GetValueOrDefault(questionId);
            try
            {
                return await _coding!.EnqueueAsync(attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId,
                    studentId, attemptId, false, questionId, operationId, run,
                    answer is null ? null : Read<AnswerPayloadDto>(answer.AnswerPayload), answer?.Revision ?? 0,
                    expectedRevision, attempt.Status == ExamAttemptStatus.Active, token);
            }
            catch (ExamAuthoringException exception)
            {
                throw new ExamAttemptException(ExamAttemptError.Conflict, "CODING_REQUEST_REJECTED", exception.Message);
            }
        }, token);
    }
}
