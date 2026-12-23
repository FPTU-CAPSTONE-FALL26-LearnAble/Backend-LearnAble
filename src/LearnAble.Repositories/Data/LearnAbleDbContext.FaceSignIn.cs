using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private Guid[] ChangedFaceOwners()
    {
        ChangeTracker.DetectChanges();
        return ChangeTracker.Entries().Where(e => e.State is EntityState.Modified or EntityState.Deleted ||
                e.State == EntityState.Added && e.Entity is FaceSignInConsent)
            .Select(e => e.Entity switch
            {
                UserPhoto photo => (Guid?)photo.UserId,
                FaceSignInConsent consent => consent.UserId,
                AppUser user when e.State == EntityState.Deleted || e.Property(nameof(AppUser.Status)).IsModified ||
                    e.Property(nameof(AppUser.Role)).IsModified || e.Property(nameof(AppUser.SecurityVersion)).IsModified ||
                    e.Property(nameof(AppUser.UniversityId)).IsModified || e.Property(nameof(AppUser.MustChangePassword)).IsModified => user.UserId,
                _ => null
            }).Where(id => id.HasValue).Select(id => id!.Value).Distinct().OrderBy(id => id).ToArray();
    }

    private async Task InvalidateFacesAsync(Guid[] owners, CancellationToken ct)
    {
        foreach (var id in owners)
        {
            if (Database.IsRelational())
            {
                await Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={id} FOR UPDATE", ct);
                await Set<FaceEmbedding>().IgnoreQueryFilters().Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
                await Set<FaceSignInTicket>().IgnoreQueryFilters().Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
            }
            else
            {
                RemoveRange(await Set<FaceEmbedding>().IgnoreQueryFilters().Where(x => x.UserId == id).ToListAsync(ct));
                RemoveRange(await Set<FaceSignInTicket>().IgnoreQueryFilters().Where(x => x.UserId == id).ToListAsync(ct));
            }
        }
    }
}
