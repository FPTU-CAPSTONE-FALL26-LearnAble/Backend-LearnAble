using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    private async Task ValidateUniversityContactWriteAsync(EntityEntry entry, CancellationToken ct)
    {
        var row = (UniversityContactRequest)entry.Entity;
        if (entry.State == EntityState.Added)
        {
            if (row.Status != UniversityContactStatus.New || row.AdminNote is not null || row.UpdatedBy is not null)
            {
                throw new UniversityAccessException("Contact requests must start without administrative changes.");
            }
            return;
        }
        if (!SystemAdministrator || entry.State != EntityState.Modified || row.UpdatedBy != _universityContext!.UserId)
        {
            throw new UniversityAccessException("Only an administrator can update contact requests.");
        }
        var original = await entry.GetDatabaseValuesAsync(ct);
        var allowed = new HashSet<string> { nameof(row.Status), nameof(row.AdminNote), nameof(row.UpdatedBy), nameof(row.UpdatedAt), nameof(row.Revision) };
        if (original is null || entry.Properties.Any(p => !allowed.Contains(p.Metadata.Name) && !Equals(p.CurrentValue, original[p.Metadata.Name])))
        {
            throw new UniversityAccessException("Submitted contact information is immutable.");
        }
    }
}
