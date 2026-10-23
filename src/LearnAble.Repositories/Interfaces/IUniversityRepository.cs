using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IUniversityRepository : IGenericRepository<University>
{
    Task<Page<University>> GetPageAsync(UniversityFilter filter, CancellationToken ct = default);
    Task<Page<University>> GetPublicLookupAsync(int pageNumber, int pageSize);
}
