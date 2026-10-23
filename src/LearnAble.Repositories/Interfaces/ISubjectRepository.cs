using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ISubjectRepository : IGenericRepository<Subject>
{
    Task<Page<Subject>> GetPageAsync(SubjectFilter filter, CancellationToken ct = default);
}
