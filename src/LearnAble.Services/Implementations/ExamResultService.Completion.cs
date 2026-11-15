using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamResultService
{
    public Task<ExamGradingDetailDto> CompleteMarkingAsync(Guid attemptId, Guid actorId, Guid expectedRevision, MarkingCompletionRequest request, CancellationToken ct)
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Lecturer, ct);
            var initial = Found(await _repository.GetAttemptAsync(attemptId, ct));
            await using var transaction = await _repository.BeginWriteAsync(initial.Enrollment.ExamScheduleId, ct);
            var data = Found(await _repository.GetDetailAsync(attemptId, ct));
            var schedule = Found(await _repository.GetScheduleAsync(data.Attempt.Enrollment.ExamScheduleId, ct));
            Mutable(schedule);
            IntegrityCleared(data.Attempt);
            Require(data.Assignment?.LecturerId == actorId, "NOT_ASSIGNED", "You are not assigned to grade this attempt.", ExamResultError.Forbidden);
            Require(data.Attempt.Status == LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Submitted && RequiresMarking(data),
                "NO_SUBMITTED_ESSAY", "Only submitted Essay attempts require marking confirmation.");
            Require(data.Result is not null, "GRADING_NOT_INITIALIZED", "Examiner must run automatic grading before marking confirmation.");
            var result = Found(data.Result);
            Revision(expectedRevision, result.Revision);
            Require(request.Note is null || request.Note.Length <= 4000, "INVALID_NOTE", "Note cannot exceed 4000 characters.", ExamResultError.InvalidRequest);
            if (request.Completed)
            {
                Require(result.GradingStatus == LearnAble.BE.Repositories.Enums.ExamGradingStatus.Complete && result.TotalScore.HasValue &&
                    result.Questions.Count == data.Questions.Count && result.Questions.All(question => question.Score.HasValue && question.Score >= 0 && question.Score <= question.MaxScore),
                    "GRADING_INCOMPLETE", "Every question must have a valid score before confirmation.");
                Require(result.SourceAnswerDigest == SourceDigest(data, schedule), "GRADING_INPUT_CHANGED", "Grading inputs changed. Regrade before confirming.");
            }
            var already = result.MarkingCompletedAt.HasValue && result.MarkingCompletedBy == actorId;
            var changed = request.Completed ? !already : result.MarkingCompletedAt.HasValue || result.ReviewedAt.HasValue;
            if (changed)
            {
                Require(request.Completed || !string.IsNullOrWhiteSpace(request.Note), "COMPLETION_REASON_REQUIRED", "Provide a reason when undoing marking completion.", ExamResultError.InvalidRequest);
                InvalidateMarking(result);
                if (request.Completed)
                {
                    result.MarkingCompletedAt = Now();
                    result.MarkingCompletedBy = actorId;
                }
                result.Revision = Guid.NewGuid();
                _repository.TouchSchedule(schedule);
                Audit(schedule, actorId, request.Completed ? "CompleteEssayMarking" : "UndoEssayMarkingCompletion", attemptId, new { request.Completed, request.Note });
                await _repository.SaveAsync(ct);
            }
            if (transaction is not null) await transaction.CommitAsync(ct);
            return await Detail(data, true, ct);
        });
    }
}
