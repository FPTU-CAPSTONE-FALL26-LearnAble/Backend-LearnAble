using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamTypeRepository : IGenericRepository<ExamType>
{
    Task<List<ExamType>> GetTypesAsync(bool includeInactive, CancellationToken ct);
    Task<ExamType?> GetTypeAsync(Guid id, CancellationToken ct);
    Task<bool> TypeCodeExistsAsync(string code, Guid exceptId, CancellationToken ct);
    Task<bool> TypeIsUsedAsync(Guid id, CancellationToken ct);
}
