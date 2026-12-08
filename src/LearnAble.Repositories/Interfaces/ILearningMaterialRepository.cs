using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ILearningMaterialRepository : IGenericRepository<LearningMaterial>
{
    Task<LearningMaterial?> GetForIndexingAsync(Guid id, CancellationToken ct);
    Task<List<KnowledgeChunk>> GetIndexAsync(Guid id, CancellationToken ct);
    Task<bool> IsIndexVersionCurrentAsync(Guid id, Guid revision, CancellationToken ct);
    void ReplaceIndex(Guid id, IReadOnlyList<KnowledgeChunk> previous, IReadOnlyList<KnowledgeChunk> chunks);
    void DiscardIndexChanges(Guid id);
    Task<List<string>> GetExtractedPagesAsync(Guid materialId, string sourceHash, CancellationToken ct);
    Task AddPagesAsync(LearningMaterial material, IReadOnlyList<string> pages, CancellationToken ct);
    Task RefreshExtractedPagesAsync(LearningMaterial material, IReadOnlyList<string> pages, CancellationToken ct);
    Task<Page<LearningMaterial>> GetPageAsync(LearningMaterialFilter filter, bool canManage, CancellationToken ct = default);
    Task<LearningMaterial?> GetVisibleAsync(Guid id, bool canManage, CancellationToken ct = default);
    Task<Guid?> GetTopicUniversityAsync(Guid topicId, CancellationToken ct);
    Task<Guid?> FindDuplicateAsync(Guid universityId, Guid exceptId, string fileHash, string? textHash, CancellationToken ct);
}
