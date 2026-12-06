using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class CurrentUserRepository(LearnAbleDbContext db) : ICurrentUserRepository
{
    public async Task<CurrentUserDetails?> GetAsync(Guid userId, CancellationToken ct)
    {
        // Admin's own account is excluded by the management query filter. Bypass
        // filters only for this exact authenticated identity, never for a user list.
        var user = await db.AppUsers.IgnoreQueryFilters().AsNoTracking().Include(item => item.University)
            .Include(item => item.StudentProfile).ThenInclude(profile => profile!.Photo).ThenInclude(photo => photo!.Upload)
            .SingleOrDefaultAsync(item => item.UserId == userId, ct);
        if (user is null) { return null; }
        var linked = await db.Set<GoogleAccountLink>().IgnoreQueryFilters().AsNoTracking().AnyAsync(link => link.UserId == userId, ct);
        return new(user, linked);
    }
}
