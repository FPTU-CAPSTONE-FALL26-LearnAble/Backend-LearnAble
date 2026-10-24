using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamAttemptStatusReader
{
    // Unknown is not NotStarted. Return NotStarted only when no attempt has ever
    // started for that enrollment; Submitted only when none is still in progress.
    // The implementation must read committed server data, scoped to the university.
    Task<IReadOnlyDictionary<Guid, ExamAttemptStatusDto>> GetStatusesAsync(IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken);
}
