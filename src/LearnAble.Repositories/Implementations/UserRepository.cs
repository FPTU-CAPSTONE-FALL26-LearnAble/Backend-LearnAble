using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class UserRepository : GenericRepository<AppUser>, IUserRepository
{
    public void AddCredentialEmail(CredentialEmail email) => Context.Add(email);
    public UserRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<AppUser>> GetPageAsync(UserFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking();
        // ---- Search: FullName or Email ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(term) || u.Email.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.Role.HasValue)
        {
            query = query.Where(u => u.Role == filter.Role.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(u => u.Status == filter.Status.Value);
        }

        if (filter.UniversityId.HasValue)
        {
            query = query.Where(u => u.UniversityId == filter.UniversityId.Value);
        }

        // ---- Sort: prefix "-" for sorting----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "-CreatedAt" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "fullname" => isDescending ? query.OrderByDescending(u => u.FullName) : query.OrderBy(u => u.FullName),
            "email" => isDescending ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
            _ => isDescending ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.UserId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<AppUser>(items, totalCount);
    }
}
