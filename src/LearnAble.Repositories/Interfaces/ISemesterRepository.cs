using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ISemesterRepository : IGenericRepository<Semester>
{
    Task<Page<Semester>> GetPageAsync(SemesterFilter filter, CancellationToken ct = default);
}
