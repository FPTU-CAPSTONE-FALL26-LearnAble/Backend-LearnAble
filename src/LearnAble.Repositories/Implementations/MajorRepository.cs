using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class MajorRepository : GenericRepository<Major>, IMajorRepository
{
    public MajorRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<Major>> GetPageAsync(MajorFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(m => m.MajorCode.ToLower().Contains(term) || m.MajorName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.DepartmentId.HasValue)
        {
            query = query.Where(m => m.DepartmentId == filter.DepartmentId.Value);
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(m => m.IsActive == filter.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "MajorCode" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "majorname" => isDescending ? query.OrderByDescending(m => m.MajorName) : query.OrderBy(m => m.MajorName),
            "createdat" => isDescending ? query.OrderByDescending(m => m.CreatedAt) : query.OrderBy(m => m.CreatedAt),
            _ => isDescending ? query.OrderByDescending(m => m.MajorCode) : query.OrderBy(m => m.MajorCode)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.MajorId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<Major>(items, totalCount);
    }
}
