using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class CurriculumRepository : GenericRepository<Curriculum>, ICurriculumRepository
{
    public CurriculumRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<Curriculum>> GetPageAsync(CurriculumFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(c => c.CurriculumCode.ToLower().Contains(term) || c.CurriculumName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.MajorId.HasValue)
        {
            query = query.Where(c => c.MajorId == filter.MajorId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(c => c.Status == filter.Status.Value);
        }

        if (filter.IntakeYear.HasValue)
        {
            query = query.Where(c => c.IntakeYear == filter.IntakeYear.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "CurriculumCode" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "curriculumname" => isDescending ? query.OrderByDescending(c => c.CurriculumName) : query.OrderBy(c => c.CurriculumName),
            "intakeyear" => isDescending ? query.OrderByDescending(c => c.IntakeYear) : query.OrderBy(c => c.IntakeYear),
            "createdat" => isDescending ? query.OrderByDescending(c => c.CreatedAt) : query.OrderBy(c => c.CreatedAt),
            _ => isDescending ? query.OrderByDescending(c => c.CurriculumCode) : query.OrderBy(c => c.CurriculumCode)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.CurriculumId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<Curriculum>(items, totalCount);
    }
}
