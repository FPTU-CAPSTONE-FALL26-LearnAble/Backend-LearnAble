using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    private async Task<IDbContextTransaction?> ValidateWriterSessionAsync(CancellationToken ct)
    {
        if (!ChangeTracker.Entries().Any(e => e.Entity is not Entities.RefreshToken && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)) return null;
        if (_universityContext?.UserId is not Guid id || _universityContext.SecurityVersion is not long version || _universityContext.Role is not string role || !ChangeTracker.HasChanges()) return null;
        IDbContextTransaction? transaction = null;
        try
        {
            if (Database.IsRelational())
            {
                if (Database.CurrentTransaction is null) transaction = await Database.BeginTransactionAsync(ct);
                await Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={id} FOR SHARE", ct);
            }
            var actor = await AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.UserId == id, ct);
            if (actor is null || actor.Status != UserStatus.Active || actor.Role.ToString() != role || actor.SecurityVersion != version || actor.MustChangePassword)
                throw new UniversityAccessException("The account session has changed. Sign in again.");
            return transaction;
        }
        catch { if (transaction is not null) await transaction.DisposeAsync(); throw; }
    }
}
