using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamAttemptService : IExamAttemptFinalizationService
{
    public async Task<int> FinalizeExpiredAsync(Guid scheduleId, Guid examinerId, CancellationToken cancellationToken)
    {
        // Independent attempt transactions, before a grading transaction is opened.
        var user = await _results.GetUserAsync(examinerId, cancellationToken);
        if (user is null || user.Role != UserRole.Examiner || user.Status != UserStatus.Active ||
            await _results.GetScheduleAsync(scheduleId, cancellationToken) is null)
        {
            throw new ExamResultException(ExamResultError.Forbidden, "FORBIDDEN", "Only an Examiner in this university can finalize expired attempts.");
        }
        var ids = await _results.GetExpiredAttemptIdsAsync(scheduleId, Now(), cancellationToken);
        var count = 0;
        foreach (var id in ids)
        {
            await using var transaction = await _attempts.BeginAttemptAsync(id, cancellationToken);
            await CommitAsync(transaction, async scope =>
            {
                var attempt = await _attempts.GetAttemptAsync(id, cancellationToken);
                if (attempt is not null && attempt.Enrollment.ExamScheduleId == scheduleId &&
                    await FinalizeIfDueAsync(await LoadStateAsync(attempt, cancellationToken), Now(), examinerId, scope, cancellationToken))
                {
                    count++;
                }
                return true;
            }, cancellationToken);
        }
        return count;
    }
}
