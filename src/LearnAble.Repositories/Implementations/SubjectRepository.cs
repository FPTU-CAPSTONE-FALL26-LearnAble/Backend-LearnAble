using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class SubjectRepository : GenericRepository<Subject>, ISubjectRepository
{
    public SubjectRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<Subject>> GetPageAsync(SubjectFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: Code or English name ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(s => s.SubjectCode.ToLower().Contains(term) || s.SubjectNameEn.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.DepartmentId.HasValue)
        {
            query = query.Where(s => s.DepartmentId == filter.DepartmentId.Value);
        }

        if (filter.UniversityId.HasValue)
        {
            query = query.Where(s => s.UniversityId == filter.UniversityId.Value);
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == filter.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "SubjectCode" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "subjectnameen" => isDescending ? query.OrderByDescending(s => s.SubjectNameEn) : query.OrderBy(s => s.SubjectNameEn),
            "createdat" => isDescending ? query.OrderByDescending(s => s.CreatedAt) : query.OrderBy(s => s.CreatedAt),
            _ => isDescending ? query.OrderByDescending(s => s.SubjectCode) : query.OrderBy(s => s.SubjectCode)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.SubjectId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<Subject>(items, totalCount);
    }
}
