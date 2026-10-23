using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamTypeRepository : GenericRepository<ExamType>, IExamTypeRepository
{
    public ExamTypeRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public Task<List<ExamType>> GetTypesAsync(bool includeInactive, CancellationToken ct)
    {
        return Context.ExamTypes.AsNoTracking().Where(e => includeInactive || e.IsActive).OrderBy(e => e.Code).ToListAsync(ct);
    }

    public Task<ExamType?> GetTypeAsync(Guid id, CancellationToken ct)
    {
        return Context.ExamTypes.FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public Task<bool> TypeCodeExistsAsync(string code, Guid exceptId, CancellationToken ct)
    {
        return Context.ExamTypes.AnyAsync(e => e.Code == code && e.Id != exceptId, ct);
    }

    // EXAM_TYPE is a global catalog. Deletion must check references in all universities.
    public Task<bool> TypeIsUsedAsync(Guid id, CancellationToken ct)
    {
        return Context.ExamSubjects.IgnoreQueryFilters().AnyAsync(e => e.ExamTypeId == id, ct);
    }
}
