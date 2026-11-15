using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class ExamResultRepository
{
    public async Task<List<ExamGradingAssignmentTarget>> GetAssignmentTargetsAsync(Guid scheduleId, CancellationToken ct)
    {
        // Fetch the room/shift's eligible attempts once, then batch-load tracked write targets.
        var attemptIds = await Context.ExamAttempts.AsNoTracking()
            .Where(attempt => attempt.Enrollment.ExamScheduleId == scheduleId &&
                attempt.Status == ExamAttemptStatus.Submitted &&
                (attempt.IntegrityReview == null || attempt.IntegrityReview.Status == ExamIntegrityStatus.Dismissed) &&
                Context.AttemptQuestionSnapshots.Any(question => question.AttemptId == attempt.AttemptId && question.QuestionType == QuestionType.Essay))
            .OrderBy(attempt => attempt.AttemptId)
            .Select(attempt => attempt.AttemptId)
            .ToListAsync(ct);
        var assignments = await Context.ExamGradingAssignments
            .Where(assignment => attemptIds.Contains(assignment.AttemptId))
            .ToDictionaryAsync(assignment => assignment.AttemptId, ct);
        var results = await Context.ExamResults
            .Where(result => attemptIds.Contains(result.AttemptId))
            .ToDictionaryAsync(result => result.AttemptId, ct);
        return attemptIds.Select(attemptId => new ExamGradingAssignmentTarget(
            attemptId, assignments.GetValueOrDefault(attemptId), results.GetValueOrDefault(attemptId))).ToList();
    }
}
