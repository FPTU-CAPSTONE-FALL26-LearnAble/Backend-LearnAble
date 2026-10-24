using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
// Replace this registration when the separate attempt module is integrated.
// Never infer NotStarted or Submitted from missing integration.
public sealed class UnavailableExamAttemptStatusReader : IExamAttemptStatusReader
{
    public Task<IReadOnlyDictionary<Guid, ExamAttemptStatusDto>> GetStatusesAsync(IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyDictionary<Guid, ExamAttemptStatusDto> result = enrollmentIds.Distinct().ToDictionary(id => id, id => new ExamAttemptStatusDto(id, ExamAttemptProgress.Unknown));
        return Task.FromResult(result);
    }
}
