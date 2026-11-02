using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamAttemptRepository
{
    // Saves, submissions and deadline finalization serialize on the attempt row.
    // Starting an attempt instead uses IExamRoomOperationRepository.BeginOperationAsync,
    // which shares this scoped DbContext and coordinates with attendance changes.
    Task<IRepositoryTransaction?> BeginAttemptAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<ExamAttempt?> GetByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken);
    Task<List<ExamAttempt>> GetByEnrollmentsAsync(IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken);
    Task<List<AttemptQuestionSnapshot>> GetQuestionsAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<List<AttemptAnswer>> GetAnswersAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<List<ExamOperation>> GetOperationsAsync(Guid attemptId, IReadOnlyCollection<Guid> operationIds, CancellationToken cancellationToken);
    void AddAttempt(ExamAttempt attempt);
    void AddAnswer(AttemptAnswer answer);
    void AddOperation(ExamOperation operation);
    void AddAudit(AuditLog audit);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
