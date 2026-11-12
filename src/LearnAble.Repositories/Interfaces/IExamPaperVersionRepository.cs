using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamPaperVersionRepository
{
    Task<ExamPaperVersion?> GetAsync(Guid id, CancellationToken ct);
    Task<ExamPaperVersion?> ForPaperAsync(Guid paperId, CancellationToken ct);
    Task<List<ExamPaperVersion>> ListAsync(CancellationToken ct);
    void Add(ExamPaperVersion version);
}
