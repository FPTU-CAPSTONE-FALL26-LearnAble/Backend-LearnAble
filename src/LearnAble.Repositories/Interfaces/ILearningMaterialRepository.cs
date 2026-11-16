using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ILearningMaterialRepository : IGenericRepository<LearningMaterial>
{
    Task AddPagesAsync(LearningMaterial material, IReadOnlyList<string> pages, CancellationToken ct);
    Task<Page<LearningMaterial>> GetPageAsync(LearningMaterialFilter filter, bool canManage, CancellationToken ct = default);
    Task<LearningMaterial?> GetVisibleAsync(Guid id, bool canManage, CancellationToken ct = default);
    Task<Guid?> GetTopicUniversityAsync(Guid topicId, CancellationToken ct);
    Task<Guid?> FindDuplicateAsync(Guid universityId, Guid exceptId, string fileHash, string? textHash, CancellationToken ct);
}
