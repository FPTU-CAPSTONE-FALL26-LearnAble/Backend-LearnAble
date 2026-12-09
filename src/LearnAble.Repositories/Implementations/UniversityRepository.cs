using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class UniversityRepository : GenericRepository<University>, IUniversityRepository
{
    public UniversityRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<University>> GetPageAsync(UniversityFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(u => u.Code.ToLower().Contains(term) || u.Name.ToLower().Contains(term) || (u.NameEn != null && u.NameEn.ToLower().Contains(term)));
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(u => u.Status == filter.Status.Value);
        }

        var descending = filter.SortBy.StartsWith('-');
        var field = (descending ? filter.SortBy[1..] : filter.SortBy).ToLower();
        query = field switch
        {
            "name" => descending ? query.OrderByDescending(u => u.Name) : query.OrderBy(u => u.Name),
            "createdat" => descending ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt),
            _ => descending ? query.OrderByDescending(u => u.Code) : query.OrderBy(u => u.Code)
        };
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.UniversityId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<University>(items, totalCount);
    }

    public async Task<Page<University>> GetPublicLookupAsync(int pageNumber, int pageSize)
    {
        var query = Context.Universities.IgnoreQueryFilters().AsNoTracking().Where(university => university.Status == UniversityStatus.Active);
        var total = await query.CountAsync();
        var items = await query.OrderBy(university => university.Code).ThenBy(university => university.UniversityId).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync();
        return new Page<University>(items, total);
    }
}
