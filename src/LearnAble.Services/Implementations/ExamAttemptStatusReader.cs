using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
// Reads committed, tenant-scoped attempt rows. NotStarted only when no attempt row exists;
// Integrity invalidation is a terminal room state; other cancellation reasons remain Unknown (fail closed).
public sealed class ExamAttemptStatusReader : IExamAttemptStatusReader
{
    private readonly IExamAttemptRepository _repository;
    public ExamAttemptStatusReader(IExamAttemptRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyDictionary<Guid, ExamAttemptStatusDto>> GetStatusesAsync(IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken)
    {
        var ids = enrollmentIds.Distinct().ToList();
        var attempts = (await _repository.GetByEnrollmentsAsync(ids, cancellationToken)).ToDictionary(x => x.EnrollmentId);
        return ids.ToDictionary(id => id, id =>
        {
            if (!attempts.TryGetValue(id, out var attempt))
            {
                return new ExamAttemptStatusDto(id, ExamAttemptProgress.NotStarted);
            }

            if (attempt.IntegrityReview?.Status == ExamIntegrityStatus.Invalidated)
            {
                return new ExamAttemptStatusDto(id, ExamAttemptProgress.Invalidated, attempt.AttemptId);
            }
            var progress = attempt.Status switch
            {
                ExamAttemptStatus.Active => ExamAttemptProgress.InProgress,
                ExamAttemptStatus.Submitted => ExamAttemptProgress.Submitted,
                _ => ExamAttemptProgress.Unknown
            };
            return new ExamAttemptStatusDto(id, progress, attempt.AttemptId);
        });
    }
}
