using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ICurriculumRepository : IGenericRepository<Curriculum>
{
    Task<Page<Curriculum>> GetPageAsync(CurriculumFilter filter, CancellationToken ct = default);
}
