using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class StudentProfileRepository : GenericRepository<StudentProfile>, IStudentProfileRepository
{
    public StudentProfileRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<StudentProfile>> GetPageAsync(StudentProfileFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Filter ----
        if (filter.UserId.HasValue)
        {
            query = query.Where(sp => sp.UserId == filter.UserId.Value);
        }

        if (filter.MajorId.HasValue)
        {
            query = query.Where(sp => sp.MajorId == filter.MajorId.Value);
        }

        if (filter.CurriculumId.HasValue)
        {
            query = query.Where(sp => sp.CurriculumId == filter.CurriculumId.Value);
        }

        if (filter.EnrollmentStatus.HasValue)
        {
            query = query.Where(sp => sp.EnrollmentStatus == filter.EnrollmentStatus.Value);
        }

        if (filter.IntakeYear.HasValue)
        {
            query = query.Where(sp => sp.IntakeYear == filter.IntakeYear.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "CreatedAt" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "intakeyear" => isDescending ? query.OrderByDescending(sp => sp.IntakeYear) : query.OrderBy(sp => sp.IntakeYear),
            "currentsemester" => isDescending ? query.OrderByDescending(sp => sp.CurrentSemester) : query.OrderBy(sp => sp.CurrentSemester),
            _ => isDescending ? query.OrderByDescending(sp => sp.CreatedAt) : query.OrderBy(sp => sp.CreatedAt)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.UserId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<StudentProfile>(items, totalCount);
    }
}
