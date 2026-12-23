using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

// Offline, narrowly scoped background operations. Every write rechecks account, consent and photo under lock.
public sealed class FaceEmbeddingRepository(DbContextOptions<LearnAbleDbContext> options) : IFaceEmbeddingRepository
{
    public async Task<IReadOnlyList<FaceEmbeddingWork>> PendingAsync(string model, int policyVersion, DateTimeOffset now, CancellationToken ct)
    {
        await using var db = new LearnAbleDbContext(options);
        var retryCutoff = now.AddMinutes(-1);
        return await (from u in db.AppUsers.AsNoTracking()
                      join p in db.Set<UserPhoto>() on u.UserId equals p.UserId
                      join preference in db.Set<FaceSignInConsent>() on u.UserId equals preference.UserId into preferences
                      from c in preferences.DefaultIfEmpty()
                      join embedding in db.Set<FaceEmbedding>() on u.UserId equals embedding.UserId into embeddings
                      from v in embeddings.DefaultIfEmpty()
                      where u.Role == UserRole.Student && u.Status == UserStatus.Active && u.UniversityId != null &&
                          u.University!.Status == UniversityStatus.Active &&
                          (c == null || c.Enabled && c.UniversityId == u.UniversityId) &&
                          p.Upload.Status == "Attached" && p.Upload.UniversityId == u.UniversityId &&
                          !(v != null && v.PhotoRevision == p.Revision && v.ConsentRevision == (c == null ? Guid.Empty : c.Revision) &&
                              v.ModelVersion == model && (v.Status != "Retry" || v.UpdatedAt > retryCutoff))
                      orderby v != null && v.Status == "Retry" && v.PhotoRevision == p.Revision &&
                          v.ConsentRevision == (c == null ? Guid.Empty : c.Revision) && v.ModelVersion == model ? 1 : 0,
                          p.UpdatedAt, u.UserId
                      select new FaceEmbeddingWork(u.UserId, u.UniversityId!.Value, p.Revision, c == null ? Guid.Empty : c.Revision,
                          p.Upload.Bucket, p.Upload.ObjectKey))
            .Take(20).ToListAsync(ct);
    }

    public async Task<bool> StoreAsync(FaceEmbeddingWork work, string model, string? encryptedVector, DateTimeOffset now, CancellationToken ct, bool retry = false)
    {
        await using var db = new LearnAbleDbContext(options);
        await using var transaction = await new RefreshTokenRepository(db).BeginRotationAsync();
        await new RefreshTokenRepository(db).LockUserAsync(work.UserId);
        var consent = await db.Set<FaceSignInConsent>().AsNoTracking().SingleOrDefaultAsync(c => c.UserId == work.UserId, ct);
        if ((consent == null ? work.ConsentRevision != Guid.Empty :
                !consent.Enabled || consent.UniversityId != work.UniversityId || consent.Revision != work.ConsentRevision) ||
            !await db.AppUsers.AnyAsync(u => u.UserId == work.UserId && u.Role == UserRole.Student &&
            u.Status == UserStatus.Active && u.UniversityId == work.UniversityId && u.University!.Status == UniversityStatus.Active, ct) ||
            !await db.Set<UserPhoto>().AnyAsync(p => p.UserId == work.UserId && p.Revision == work.PhotoRevision &&
                p.Upload.Status == "Attached" && p.Upload.UniversityId == work.UniversityId, ct))
            return false;
        var row = await db.Set<FaceEmbedding>().SingleOrDefaultAsync(v => v.UserId == work.UserId, ct);
        if (row is null) { row = new FaceEmbedding { UserId = work.UserId }; db.Add(row); }
        row.UniversityId = work.UniversityId; row.PhotoRevision = work.PhotoRevision;
        row.ConsentRevision = work.ConsentRevision; row.ModelVersion = model;
        row.EncryptedVector = encryptedVector; row.Status = retry ? "Retry" : encryptedVector is null ? "Unusable" : "Ready"; row.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return true;
    }

    public async Task PurgeAsync(DateTimeOffset now, int retentionDays, CancellationToken ct)
    {
        await using var db = new LearnAbleDbContext(options);
        var cutoff = now.AddDays(-retentionDays);
        var stale = db.Set<FaceEmbedding>().Where(v => !db.AppUsers.Any(u => u.UserId == v.UserId && u.Role == UserRole.Student &&
            u.Status == UserStatus.Active && u.UniversityId == v.UniversityId && u.University!.Status == UniversityStatus.Active) ||
            db.Set<FaceSignInConsent>().Any(c => c.UserId == v.UserId &&
                (!c.Enabled || c.UniversityId != v.UniversityId || c.Revision != v.ConsentRevision)) ||
            v.ConsentRevision != Guid.Empty && !db.Set<FaceSignInConsent>().Any(c => c.UserId == v.UserId) ||
            !db.Set<UserPhoto>().Any(p => p.UserId == v.UserId && p.Revision == v.PhotoRevision));
        if (db.Database.IsRelational())
        {
            await stale.ExecuteDeleteAsync(ct);
            await db.Set<FaceSignInTicket>().Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync(ct);
            await db.Set<FaceSignInAttempt>().Where(a => a.CreatedAt < cutoff).ExecuteDeleteAsync(ct);
        }
        else
        {
            db.RemoveRange(await stale.ToListAsync(ct));
            db.RemoveRange(await db.Set<FaceSignInTicket>().Where(t => t.ExpiresAt <= now).ToListAsync(ct));
            db.RemoveRange(await db.Set<FaceSignInAttempt>().Where(a => a.CreatedAt < cutoff).ToListAsync(ct));
            await db.SaveChangesAsync(ct);
        }
    }
}
