using System.Text.Json;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class PracticeService
{
    public async Task<CodingJobDto> EnqueueCodeAsync(Guid sessionId, Guid attemptId, Guid questionId,
        Guid operationId, long expectedRevision, bool run, CancellationToken token)
    {
        if (selfPaced is not null && await selfPaced.ActivityAsync(sessionId, token) is not null)
        {
            return await InSelfAttempt(attemptId, true, async (attempt, actor) =>
            {
                Require(attempt.Participant.PracticeSessionId == sessionId, "Attempt not found.", ExamError.NotFound);
                var question = Frozen(attempt.SnapshotJson).SingleOrDefault(q => q.QuestionId == questionId);
                Require(question?.Snapshot.QuestionType == QuestionType.Coding, "Coding question not found.", ExamError.NotFound);
                var saved = attempt.Answers.SingleOrDefault(a => a.QuestionId == questionId);
                return await CodingJobs.EnqueueAsync(attempt.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId, actor,
                    attemptId, true, questionId, operationId, run, saved is null ? null : JsonSerializer.Deserialize<AnswerPayloadDto>(saved.PayloadJson, Json),
                    saved?.Revision ?? 0, expectedRevision, attempt.Status == "Active", token);
            }, token);
        }
        ExamAuthoringException? rejected = null;
        var result = await InSession<CodingJobDto?>(sessionId, true, async (session, actor, _) =>
        {
            var participant = session.Participants.Single(item => item.StudentId == actor);
            var attempt = participant.Attempt;
            Require(attempt is not null && attempt.PracticeAttemptId == attemptId, "Attempt not found.", ExamError.NotFound);
            var question = Frozen(attempt!.SnapshotJson).SingleOrDefault(item => item.QuestionId == questionId);
            Require(question?.Snapshot.QuestionType == QuestionType.Coding, "Coding question not found.", ExamError.NotFound);
            var answer = attempt.Answers.SingleOrDefault(item => item.QuestionId == questionId);
            try
            {
                // PracticeService owns the session lock and persists the job with finalization.
                return await CodingJobs.EnqueueAsync(session.ExamPaper.ExamSubject.Subject.UniversityId, actor,
                    attemptId, true, questionId, operationId, run,
                    answer is null ? null : JsonSerializer.Deserialize<AnswerPayloadDto>(answer.PayloadJson, Json),
                    answer?.Revision ?? 0, expectedRevision, attempt.SubmittedAt is null && Now < attempt.DeadlineAt &&
                    Status(session) == "Open", token);
            }
            catch (ExamAuthoringException exception) when (attempt.SubmittedAt is not null)
            {
                rejected = exception;
                return null;
            }
        }, token);
        return rejected is null ? result! : throw rejected;
    }
}
