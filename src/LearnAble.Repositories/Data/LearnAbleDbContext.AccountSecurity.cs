using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    internal async Task SetLoginSessionAsync(Guid userId, Guid sessionId)
    {
        var user = await AppUsers.IgnoreQueryFilters().SingleAsync(u => u.UserId == userId);
        user.ActiveSessionId = sessionId;
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged))
        {
            if (!ReferenceEquals(entry.Entity, user) || entry.State != EntityState.Modified ||
                entry.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(AppUser.ActiveSessionId)))
                throw new UniversityAccessException("Unexpected data in a login session transaction.");
        }
        await base.SaveChangesAsync(true, CancellationToken.None);
        Entry(user).State = EntityState.Detached;
    }

    internal async Task SaveAccountSecurityChangesAsync(Guid actorId, Guid targetId, string action, CancellationToken ct)
    {
        if (_universityContext is not null && _universityContext.UserId != actorId)
            throw new UniversityAccessException("Account security actor does not match the request.");
        if (_universityContext?.SecurityVersion is long version)
        {
            var actor = await AppUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.UserId == actorId, ct);
            // Self password changes already incremented the target version inside this transaction.
            var expectedVersion = action == "ChangePassword" && Database.IsRelational() ? version + 1 : version;
            if (actor.SecurityVersion != expectedVersion || actor.Role.ToString() != _universityContext.Role || actor.Status != Enums.UserStatus.Active)
                throw new UniversityAccessException("The account session has changed. Sign in again.");
        }
        var mailTarget = AppUsers.Local.SingleOrDefault(x => x.UserId == targetId) ??
            await AppUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.UserId == targetId, ct);
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var allowed = entry.Entity switch
            {
                AuditLog a => entry.State == EntityState.Added && a.EntityType == "AccountSecurity" && a.ActorId == actorId && a.EntityId == targetId && a.Action == action,
                AppUser u => entry.State == EntityState.Modified && u.UserId == targetId,
                RefreshToken t => entry.State == EntityState.Modified && t.UserId == targetId && t.IsRevoked,
                CredentialEmail e => entry.State == EntityState.Added && e.UserId == targetId && IsValidCredentialEmail(e),
                _ => false
            };
            if (!allowed) throw new UniversityAccessException("Unexpected data in an account security transaction.");
        }
        await InvalidateFacesAsync([targetId], ct);
        await base.SaveChangesAsync(true, ct);

        bool IsValidCredentialEmail(CredentialEmail email)
        {
            return action == "ResetPassword" && email.Kind == "PasswordReset" && email.Status == "Pending" &&
                mailTarget.Email == email.Recipient && mailTarget.SecurityVersion == email.SecurityVersion;
        }
    }
}
