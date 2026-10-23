using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class LecturerProfileRepository : GenericRepository<LecturerProfile>, ILecturerProfileRepository
{
    public LecturerProfileRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<LecturerProfile>> GetPageAsync(LecturerProfileFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: AcademicRank or OfficeRoom ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(lp => (lp.AcademicRank != null && lp.AcademicRank.ToLower().Contains(term)) || (lp.OfficeRoom != null && lp.OfficeRoom.ToLower().Contains(term)));
        }

        // ---- Filter ----
        if (filter.UserId.HasValue)
        {
            query = query.Where(lp => lp.UserId == filter.UserId.Value);
        }

        if (filter.DepartmentId.HasValue)
        {
            query = query.Where(lp => lp.DepartmentId == filter.DepartmentId.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "CreatedAt" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "academicrank" => isDescending ? query.OrderByDescending(lp => lp.AcademicRank) : query.OrderBy(lp => lp.AcademicRank),
            "hiredate" => isDescending ? query.OrderByDescending(lp => lp.HireDate) : query.OrderBy(lp => lp.HireDate),
            _ => isDescending ? query.OrderByDescending(lp => lp.CreatedAt) : query.OrderBy(lp => lp.CreatedAt)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.UserId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<LecturerProfile>(items, totalCount);
    }
}
