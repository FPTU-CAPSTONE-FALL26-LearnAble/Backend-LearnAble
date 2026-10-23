using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IStudentProfileRepository : IGenericRepository<StudentProfile>
{
    Task<Page<StudentProfile>> GetPageAsync(StudentProfileFilter filter, CancellationToken ct = default);
}
