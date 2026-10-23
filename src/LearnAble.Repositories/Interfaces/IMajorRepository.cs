using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IMajorRepository : IGenericRepository<Major>
{
    Task<Page<Major>> GetPageAsync(MajorFilter filter, CancellationToken ct = default);
}
