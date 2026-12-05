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
        return Context.ExamTypes.FirstOrDefaultAsync(e => e.ExamTypeId == id, ct);
    }

    public Task<bool> TypeCodeExistsAsync(string code, Guid exceptId, CancellationToken ct)
    {
        return Context.ExamTypes.AnyAsync(e => e.Code == code && e.ExamTypeId != exceptId, ct);
    }

    private async Task<bool> IsUsedAsync(Guid id, CancellationToken ct)
    {
        return await Context.ExamSubjects.IgnoreQueryFilters().AnyAsync(e => e.ExamTypeId == id, ct) || await Context.Questions.IgnoreQueryFilters().AnyAsync(q => q.ExamTypeId == id, ct);
    }

    // Check all references before deletion, including any inconsistent legacy test data.
    public Task<bool> TypeIsUsedAsync(Guid id, CancellationToken ct)
    {
        return IsUsedAsync(id, ct);
    }
}
