using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ILecturerProfileRepository : IGenericRepository<LecturerProfile>
{
    Task<Page<LecturerProfile>> GetPageAsync(LecturerProfileFilter filter, CancellationToken ct = default);
}
