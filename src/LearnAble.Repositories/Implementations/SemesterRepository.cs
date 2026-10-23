using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class SemesterRepository : GenericRepository<Semester>, ISemesterRepository
{
    public SemesterRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<Semester>> GetPageAsync(SemesterFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(s => s.SemesterCode.ToLower().Contains(term) || s.SemesterName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.Status.HasValue)
        {
            query = query.Where(s => s.Status == filter.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.AcademicYear))
        {
            var academicYear = filter.AcademicYear.Trim();
            query = query.Where(s => s.AcademicYear == academicYear);
        }

        if (filter.UniversityId.HasValue)
        {
            query = query.Where(s => s.UniversityId == filter.UniversityId.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "StartDate" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "semestercode" => isDescending ? query.OrderByDescending(s => s.SemesterCode) : query.OrderBy(s => s.SemesterCode),
            "semestername" => isDescending ? query.OrderByDescending(s => s.SemesterName) : query.OrderBy(s => s.SemesterName),
            "createdat" => isDescending ? query.OrderByDescending(s => s.CreatedAt) : query.OrderBy(s => s.CreatedAt),
            _ => isDescending ? query.OrderByDescending(s => s.StartDate) : query.OrderBy(s => s.StartDate)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.SemesterId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<Semester>(items, totalCount);
    }
}
