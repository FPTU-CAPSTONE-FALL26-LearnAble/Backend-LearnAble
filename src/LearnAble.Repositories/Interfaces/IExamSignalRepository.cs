using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamSignalRepository
{
    Task<List<Guid>> CandidatesAsync(DateTimeOffset cutoff, DateTimeOffset healthySince, DateTimeOffset now, CancellationToken token);
    Task<IRepositoryTransaction?> BeginAsync(Guid attemptId, CancellationToken token);
    Task<ExamAttempt?> AttemptAsync(Guid attemptId, CancellationToken token);
    Task<ExamAttemptMonitoringState?> StateAsync(Guid attemptId, CancellationToken token);
    Task<ExamAttemptSignalIncident?> OpenIncidentAsync(Guid attemptId, CancellationToken token);
    Task<bool> GradingStartedAsync(Guid attemptId, CancellationToken token);
    void AddIncident(ExamAttemptSignalIncident incident);
    void AddReview(ExamAttemptIntegrityReview review);
    void AddEvent(ExamAttemptIntegrityEvent entry);
    Task SaveAsync(CancellationToken token);
}
