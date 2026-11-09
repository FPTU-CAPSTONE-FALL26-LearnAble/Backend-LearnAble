using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private async Task ValidateGestureWritesAsync(List<EntityEntry> changes, CancellationToken cancellationToken)
    {
        var entries = changes.Where(entry => entry.Entity is GestureSetting or GestureBinding ||
            entry.Entity is AuditLog { EntityType: "GestureConfiguration" }).ToList();
        if (entries.Count == 0) return;
        var actorId = _universityContext!.UserId;
        var actor = await AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId, cancellationToken);
        if (!SystemAdministrator || actor is null || actor.Role != UserRole.Admin || actor.Status != UserStatus.Active)
            throw new UniversityAccessException("Only an active system Admin can append gesture configurations.");
        if (entries.Any(entry => entry.State != EntityState.Added))
            throw new UniversityAccessException("Gesture versions, bindings and their audit records are immutable.");
        var settings = entries.Select(entry => entry.Entity).OfType<GestureSetting>().ToList();
        var audits = entries.Select(entry => entry.Entity).OfType<AuditLog>().ToList();
        if (settings.Count != 1 || audits.Count != 1)
            throw new UniversityAccessException("A new gesture configuration and its audit must be appended together.");
        var setting = settings[0];
        if (setting.Version <= 1 || setting.SettingId == Guid.Empty || setting.UpdatedBy != actorId ||
            audits[0].ActorId != actorId || audits[0].EntityId != setting.SettingId || audits[0].Action != "UpdateGestureConfiguration")
            throw new UniversityAccessException("Invalid gesture configuration owner/version or audit.");
        foreach (var binding in entries.Select(entry => entry.Entity).OfType<GestureBinding>())
        {
            if (binding.SettingId != setting.SettingId || binding.UpdatedBy != actorId || binding.UpdatedAt != setting.UpdatedAt)
                throw new UniversityAccessException("Bindings must belong to the new gesture version and its authenticated writer.");
        }
    }
}
