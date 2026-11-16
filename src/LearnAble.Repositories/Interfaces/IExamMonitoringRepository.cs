using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamMonitoringRepository
{
    Task<IRepositoryTransaction?> LockAttemptAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<ExamAttemptMonitoringState?> GetStateAsync(Guid attemptId, CancellationToken cancellationToken);
    void Add(ExamAttemptMonitoringState state);
    Task RecoverSignalAsync(Guid attemptId, DateTimeOffset receivedAt, CancellationToken token);
    Task SaveAsync(CancellationToken cancellationToken);
    Task<List<ExamMonitoringRow>> ListAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<(Guid AttemptId, string Payload)>> AnswersAsync(Guid scheduleId, CancellationToken cancellationToken);
}
