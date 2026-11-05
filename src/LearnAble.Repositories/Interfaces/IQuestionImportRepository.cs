using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IQuestionImportRepository
{
    Task<QuestionImportCatalog?> GetCatalogAsync(Guid subjectId, CancellationToken cancellationToken);
    Task<bool> IsLecturerAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlySet<QuestionImportCandidate>> FindDuplicatesAsync(IReadOnlyList<QuestionImportCandidate> candidates, CancellationToken cancellationToken);
    Task<IRepositoryTransaction?> BeginImportAsync(Guid subjectId, Guid actorId, Guid[] topicIds, Guid[] examTypeIds, CancellationToken cancellationToken);
    Task SaveBatchAsync(IReadOnlyList<Question> questions, CancellationToken cancellationToken);
}
