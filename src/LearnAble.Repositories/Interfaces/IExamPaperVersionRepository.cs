using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamPaperVersionRepository
{
    Task<ExamPaperVersion?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamPaperVersion?> GetByPaperIdAsync(Guid paperId, CancellationToken cancellationToken);
    Task<List<ExamPaperVersion>> GetVersionsAsync(CancellationToken cancellationToken);
    void AddVersion(ExamPaperVersion version);
}
