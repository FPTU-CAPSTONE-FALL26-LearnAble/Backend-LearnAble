using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamIntegrityRepository
{
    Task<IRepositoryTransaction?> BeginWriteAsync(Guid scheduleId, Guid attemptId, CancellationToken cancellationToken);
    Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, bool tracked, CancellationToken cancellationToken);
    Task<ExamSchedule?> GetScheduleAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<bool> IsAssignedAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken);
    Task<bool> HasResultAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<ExamAttemptIntegrityEvent?> GetOperationAsync(Guid attemptId, Guid operationId, CancellationToken cancellationToken);
    Task<Page<ExamAttemptIntegrityEvent>> GetEventsAsync(Guid attemptId, int page, int size, CancellationToken cancellationToken);
    Task<Page<ExamAttemptIntegrityReview>> ListAsync(Guid scheduleId, ExamIntegrityStatus? status, int page, int size, CancellationToken cancellationToken);
    Task<int> CountEventsAsync(Guid attemptId, CancellationToken cancellationToken);
    void AddReview(ExamAttemptIntegrityReview review);
    void AddEvent(ExamAttemptIntegrityEvent entry);
    void AddAudit(AuditLog audit);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
