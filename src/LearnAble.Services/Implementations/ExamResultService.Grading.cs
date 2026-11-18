using System.Globalization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamResultService
{
    public Task<AutoGradingResultDto> AutoGradeAsync(
        Guid scheduleId,
        Guid actorId,
        Guid expectedRevision,
        CancellationToken cancellationToken
    )
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Examiner, cancellationToken);
            var initial = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            Mutable(initial);
            Revision(expectedRevision, initial.ResultsRevision);
            var finalized = await _finalizer.FinalizeExpiredAsync(scheduleId, actorId, cancellationToken);
            await using var transaction = await _repository.BeginWriteAsync(scheduleId, cancellationToken);
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            Mutable(schedule);
            Revision(expectedRevision, schedule.ResultsRevision);
            Require(await _repository.GetPendingIntegrityCountAsync(scheduleId, cancellationToken) == 0,
                "INTEGRITY_REVIEW_PENDING", "Resolve all pending integrity reports before automatic grading.");
            var data = await _repository.GetSubmittedAsync(scheduleId, cancellationToken);
            var changed = 0;
            foreach (var attempt in data)
            {
                Require(attempt.Questions.Count > 0 && attempt.Attempt.ReceiptJson is not null, "INVALID_GRADING_DATA", "Submitted attempt must have frozen questions and a submission receipt.");
                var source = SourceDigest(attempt, schedule);
                var result = attempt.Result;
                if (result is not null && result.SourceAnswerDigest == source && result.EngineVersion == _engine.Version)
                {
                    continue;
                }

                if (result is null)
                {
                    result = new ExamResult
                    {
                        AttemptId = attempt.Attempt.AttemptId
                    };
                    _repository.AddResult(result);
                }

                var answers = attempt.Answers.ToDictionary(a => a.ExamQuestionId);
                foreach (var question in attempt.Questions)
                {
                    var frozen = _snapshotReader is null ? Read<FrozenQuestion>(question.ContentSnapshot) : await _snapshotReader.ReadQuestionAsync(question.ContentSnapshot, question.ExamQuestionId, cancellationToken);
                    Require(frozen.QuestionType == question.QuestionType.ToContract(), "INVALID_GRADING_DATA", "Frozen question type does not match the attempt.");
                    var answer = answers.GetValueOrDefault(question.ExamQuestionId);
                    var payload = answer is null ? null : Read<AnswerPayloadDto>(answer.AnswerPayload);
                    decimal? score;
                    if (frozen.QuestionType == QuestionType.Coding)
                    {
                        score = await _coding!.FinalScoreAsync(attempt.Attempt.AttemptId, false, question.ExamQuestionId, cancellationToken);
                        Require(score.HasValue, "CODING_GRADING_PENDING", "Resolve pending Coding jobs before automatic grading.");
                    }
                    else
                    {
                        score = _engine.Grade(frozen, question.MaxScore, payload,
                            (attempt.Attempt.SnapshotScoringPolicy ?? schedule.ExamSubject.ScoringPolicy).ToContract());
                    }
                    // Stamp the exact per-question grading input, including answer bytes.
                    var snapshotDigest = Digest(question.ContentSnapshot + "|" + question.MaxScore.ToString(CultureInfo.InvariantCulture) + "|" + (answer?.AnswerPayload ?? "null"));
                    var grade = result.Questions.SingleOrDefault(q => q.ExamQuestionId == question.ExamQuestionId);
                    var isNew = grade is null;
                    if (grade is null)
                    {
                        grade = new ExamQuestionResult
                        {
                            AttemptId = result.AttemptId,
                            ExamQuestionId = question.ExamQuestionId
                        };
                        result.Questions.Add(grade);
                    }

                    var essay = frozen.QuestionType == QuestionType.Essay;
                    var preserveManual = !isNew && essay && grade.SourceAnswerRevision == (answer?.Revision ?? 0) && grade.SourceSnapshotDigest == snapshotDigest;
                    if (!preserveManual)
                    {
                        grade.Score = score;
                        grade.Feedback = null;
                        grade.GradedBy = score.HasValue ? actorId : null;
                        grade.GradedAt = score.HasValue ? Now() : null;
                    }

                    grade.MaxScore = question.MaxScore;
                    grade.SourceSnapshotDigest = snapshotDigest;
                    grade.SourceAnswerRevision = answer?.Revision ?? 0;
                    grade.GradingMethod = essay ? LearnAble.BE.Repositories.Enums.ExamGradingMethod.Manual : LearnAble.BE.Repositories.Enums.ExamGradingMethod.Automatic;
                }

                result.SourceAnswerDigest = source;
                result.EngineVersion = _engine.Version;
                result.ScoringPolicy = attempt.Attempt.SnapshotScoringPolicy ?? schedule.ExamSubject.ScoringPolicy;
                result.GradedAt = Now();
                result.GradedBy = actorId;
                Recalculate(result);
                changed++;
            }

            if (changed > 0)
            {
                _repository.TouchSchedule(schedule);
                Audit(schedule, actorId, "AutoGradeExamSchedule", scheduleId, new { graded = changed, engineVersion = _engine.Version });
                await _repository.SaveAsync(cancellationToken);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return new AutoGradingResultDto(scheduleId, schedule.ResultsRevision, changed, data.Count - changed, finalized);
        });
    }

    public Task<ExamGradingDetailDto> GradeEssayAsync(
        Guid attemptId,
        Guid questionId,
        Guid actorId,
        Guid expectedRevision,
        GradeEssayRequest request,
        CancellationToken cancellationToken
    )
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Lecturer, cancellationToken);
            var initial = Found(await _repository.GetAttemptAsync(attemptId, cancellationToken));
            await using var transaction = await _repository.BeginWriteAsync(initial.Enrollment.ExamScheduleId, cancellationToken);
            var data = Found(await _repository.GetDetailAsync(attemptId, cancellationToken));
            var schedule = Found(await _repository.GetScheduleAsync(data.Attempt.Enrollment.ExamScheduleId, cancellationToken));
            Mutable(schedule);
            IntegrityCleared(data.Attempt);
            var assignment = await _repository.GetAssignmentAsync(attemptId, cancellationToken);
            Require(assignment?.LecturerId == actorId, "NOT_ASSIGNED", "You are not assigned to grade this attempt.", ExamResultError.Forbidden);
            Require(data.Attempt.Status == LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Submitted, "ATTEMPT_NOT_SUBMITTED", "Only submitted attempts can be graded.");
            Require(data.Result is not null, "GRADING_NOT_INITIALIZED", "Examiner must run automatic grading before Essay marking.");
            var result = Found(data.Result);
            Revision(expectedRevision, result.Revision);
            var snapshot = Found(data.Questions.SingleOrDefault(q => q.ExamQuestionId == questionId));
            Require(snapshot.QuestionType == LearnAble.BE.Repositories.Enums.QuestionType.Essay, "NOT_ESSAY", "This endpoint only grades Essay questions.", ExamResultError.InvalidRequest);
            Require(request.Score >= 0 && request.Score <= snapshot.MaxScore && decimal.Round(request.Score, 2) == request.Score, "INVALID_SCORE", "Score must be between zero and the frozen maximum, with at most two decimal places.", ExamResultError.InvalidRequest);
            Require(request.Feedback is null || request.Feedback.Length <= 4000, "INVALID_FEEDBACK", "Feedback cannot exceed 4000 characters.", ExamResultError.InvalidRequest);
            var grade = Found(result.Questions.SingleOrDefault(q => q.ExamQuestionId == questionId));
            if (grade.Score != request.Score || grade.Feedback != request.Feedback)
            {
                var before = grade.Score;
                grade.Score = request.Score;
                grade.Feedback = request.Feedback;
                grade.GradedAt = Now();
                grade.GradedBy = actorId;
                result.GradedAt = Now();
                result.GradedBy = actorId;
                Recalculate(result);
                _repository.TouchSchedule(schedule);
                Audit(schedule, actorId, "GradeEssay", attemptId, new { questionId, before, after = request.Score });
                await _repository.SaveAsync(cancellationToken);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return await Detail(data, true, cancellationToken);
        });
    }
}
