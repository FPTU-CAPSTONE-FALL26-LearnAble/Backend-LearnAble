using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamTimeExtensionRepository
{
    Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct);
    Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, bool tracked, CancellationToken ct);
    Task<AuditLog?> GetOperationAsync(Guid operationId, Guid universityId, CancellationToken ct);
    void AddAudit(AuditLog audit);
    Task SaveAsync(CancellationToken ct);
}
