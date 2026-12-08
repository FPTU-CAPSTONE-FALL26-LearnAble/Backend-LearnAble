using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class DesktopReleaseRepository(LearnAbleDbContext db) : IDesktopReleaseRepository
{
    public Task<List<DesktopRelease>> ListAsync(CancellationToken ct) => db.DesktopReleases.AsNoTracking()
        .OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    public Task<DesktopRelease?> FindAsync(Guid id, CancellationToken ct) =>
        db.DesktopReleases.SingleOrDefaultAsync(x => x.DesktopReleaseId == id, ct);
    public Task<DesktopRelease?> PublishedAsync(string platform, CancellationToken ct) =>
        db.DesktopReleases.AsNoTracking().SingleOrDefaultAsync(x => x.Platform == platform && x.IsPublished, ct);
    public Task<bool> VersionExistsAsync(string platform, string version, CancellationToken ct) =>
        db.DesktopReleases.AnyAsync(x => x.Platform == platform && x.Version == version, ct);
    public async Task<IRepositoryTransaction?> BeginAsync(CancellationToken ct)
    {
        if (!db.Database.IsRelational()) return null;
        var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(83002142)", ct);
        return new RepositoryTransaction(transaction);
    }
    public void Add(DesktopRelease release) => db.DesktopReleases.Add(release);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
