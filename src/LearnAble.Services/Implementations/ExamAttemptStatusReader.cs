using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
// Reads committed, tenant-scoped attempt rows. NotStarted only when no attempt row exists;
// a Cancelled attempt has no approved room-operation meaning yet, so it stays Unknown (fail closed).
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
