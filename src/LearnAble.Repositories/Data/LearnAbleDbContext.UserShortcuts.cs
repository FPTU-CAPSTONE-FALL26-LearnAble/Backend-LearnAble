using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private async Task ValidateUserShortcutWriteAsync(EntityEntry entry, CancellationToken cancellationToken)
    {
        var shortcut = (UserShortcut)entry.Entity;
        var actorId = _universityContext!.UserId;
        var actor = await AppUsers.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(user => user.UserId == actorId, cancellationToken);
        if (actor is null || actor.Status != UserStatus.Active || !Enum.IsDefined(actor.Role) ||
            shortcut.UserId != actor.UserId ||
            (actor.Role == UserRole.Admin ? !SystemAdministrator : SystemAdministrator || actor.UniversityId != CurrentUniversityId))
        {
            throw new UniversityAccessException("Only the active owner can change personal shortcuts.");
        }

        if (entry.State != EntityState.Added)
        {
            var original = await entry.GetDatabaseValuesAsync(cancellationToken);
            if (original is null || (Guid)original[nameof(UserShortcut.UserId)]! != actor.UserId)
            {
                throw new UniversityAccessException("Shortcut not found.");
            }

            if (!Equals(original[nameof(UserShortcut.CreatedAt)], shortcut.CreatedAt))
            {
                throw new UniversityAccessException("Shortcut creation time is immutable.");
            }
        }
    }
}
