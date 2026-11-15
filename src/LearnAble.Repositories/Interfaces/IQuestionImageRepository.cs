using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IQuestionImageRepository
{
    Task<IRepositoryTransaction?> BeginWriteAsync(Guid questionId, CancellationToken cancellationToken);
    Task<Question?> GetQuestionAsync(Guid questionId, bool tracked, CancellationToken cancellationToken);
    Task PrepareOrderAsync(Guid questionId, CancellationToken cancellationToken);
    void AddImage(QuestionImage image);
    void RemoveImage(QuestionImage image);
    void AddAudit(AuditLog audit);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
