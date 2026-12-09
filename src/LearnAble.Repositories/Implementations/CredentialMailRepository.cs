using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Repositories.Implementations;

// Recovery and workers have no tenant session. This private context is never
// exposed to HTTP consumers; all reads and writes use explicit account IDs.
public sealed class CredentialMailRepository(DbContextOptions<LearnAbleDbContext> options, ILogger<CredentialMailRepository>? logger = null) : ICredentialMailRepository, IAsyncDisposable
{
    private readonly LearnAbleDbContext db = new(options);
    public async Task<IRepositoryTransaction?> BeginUserAsync(Guid id, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) { return null; }
        var transaction = new RepositoryTransaction(await db.Database.BeginTransactionAsync(ct));
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={id} FOR UPDATE", ct);
            return transaction;
        }
        catch { await transaction.DisposeAsync(); throw; }
    }
    public Task<AppUser?> FindUserAsync(string email, CancellationToken ct) => db.AppUsers.AsNoTracking()
        .SingleOrDefaultAsync(x => x.Email.ToLower() == email && x.Status == UserStatus.Active &&
            (x.Role == UserRole.Admin || x.University != null && x.University.Status == UniversityStatus.Active), ct);
    public Task<AppUser?> UserAsync(Guid id, CancellationToken ct) => db.AppUsers.Include(x => x.University).SingleOrDefaultAsync(x => x.UserId == id, ct);
    public Task<CredentialEmail?> LatestRecoveryAsync(Guid id, CancellationToken ct) => db.Set<CredentialEmail>()
        .Where(x => x.UserId == id && x.Kind == "PasswordRecovery").OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
    public Task<int> RecentRecoveryCountAsync(Guid id, DateTimeOffset since, CancellationToken ct) => db.Set<CredentialEmail>().CountAsync(x => x.UserId == id && x.Kind == "PasswordRecovery" && x.CreatedAt >= since, ct);
    public Task<CredentialEmail?> LatestEmailAsync(Guid id, CancellationToken ct) => db.Set<CredentialEmail>()
        .Where(x => x.UserId == id).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException error)
        { throw new Exceptions.RepositoryException(Exceptions.PersistenceFailure.Concurrency, inner: error); }
    }
    public async Task ResetAsync(AppUser user, CredentialEmail email, DateTimeOffset now, CancellationToken ct)
    {
        if (email.Kind != "PasswordRecovery" || email.Status != "Pending" || email.UserId != user.UserId || email.SecurityVersion != user.SecurityVersion ||
            db.Entry(user).Property(x => x.SecurityVersion).OriginalValue + 1 != user.SecurityVersion)
        { throw new InvalidOperationException("Invalid recovery write."); }
        foreach (var token in await db.RefreshTokens.Where(x => x.UserId == user.UserId && !x.IsRevoked).ToListAsync(ct)) { token.IsRevoked = true; }
        db.Add(email);
        db.AuditLogs.Add(new AuditLog { ActorId = user.UserId, EntityId = user.UserId, EntityType = "AccountSecurity", Action = "PasswordRecovery", Changes = "{}", OccurredAt = now });
        await SaveAsync(ct);
    }
    public async Task<CredentialEmail?> ClaimAsync(DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var query = db.Set<CredentialEmail>().Where(x => x.ExpiresAt > now &&
            (x.Status == "Pending" && x.NextAttemptAt <= now || x.Status == "Processing" && x.LeaseUntil < now));
        var email = await query.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (email is null) { return null; }
        email.Status = "Processing"; email.LeaseId = Guid.NewGuid(); email.LeaseUntil = now.AddMinutes(2); email.Attempts++;
        try { await db.SaveChangesAsync(ct); return email; }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return null; }
    }
    public async Task<bool> IsCurrentAsync(CredentialEmail email, DateTimeOffset now, CancellationToken ct) =>
        await ValidateAsync(email, now, ct) == CredentialEmailValidationResult.Valid;

    public async Task<CredentialEmailValidationResult> ValidateAsync(CredentialEmail email, DateTimeOffset now, CancellationToken ct)
    {
        if (!await db.Set<CredentialEmail>().AsNoTracking().AnyAsync(x => x.Id == email.Id && x.LeaseId == email.LeaseId && x.LeaseUntil > now && x.Status == "Processing", ct))
        {
            return CredentialEmailValidationResult.LeaseLost;
        }
        var user = await db.AppUsers.AsNoTracking()
            .Where(x => x.UserId == email.UserId)
            .Select(x => new { x.Status, x.Role, x.SecurityVersion, x.Email, UniversityStatus = (UniversityStatus?)x.University.Status })
            .SingleOrDefaultAsync(ct);
        if (user is null || user.Status != UserStatus.Active) { return CredentialEmailValidationResult.AccountUnavailable; }
        if (user.Role != UserRole.Admin && user.UniversityStatus != UniversityStatus.Active) { return CredentialEmailValidationResult.UniversityInactive; }
        if (user.SecurityVersion != email.SecurityVersion) { return CredentialEmailValidationResult.SecurityVersionChanged; }
        if (user.Email != email.Recipient) { return CredentialEmailValidationResult.RecipientChanged; }
        if (email.ExpiresAt <= now) { return CredentialEmailValidationResult.Expired; }
        return CredentialEmailValidationResult.Valid;
    }
    public async Task CompleteAsync(CredentialEmail email, string status, DateTimeOffset now, string? messageId, CancellationToken ct)
    {
        email.Status = status; email.LeaseUntil = null;
        email.NextAttemptAt = now.AddSeconds(Math.Min(1800, 30 * Math.Pow(2, email.Attempts - 1)));
        if (status == "Sent") { email.SentAt = now; email.ProviderMessageId = messageId; }
        if (status is "Sent" or "Cancelled") { email.EncryptedPayload = null; }
        await SaveAsync(ct);
    }
    public async Task PurgeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var expired = await db.Set<CredentialEmail>().Where(x => x.EncryptedPayload != null && x.ExpiresAt <= now).Take(100).ToListAsync(ct);
        foreach (var email in expired)
        { email.EncryptedPayload = null; email.Status = "Cancelled"; email.LeaseId = Guid.NewGuid(); }
        await SaveAsync(ct);
        foreach (var email in expired)
        {
            logger?.LogInformation("Credential email {Id} cancelled ({Reason}).", email.Id, CredentialEmailValidationResult.Expired);
        }
    }
    public ValueTask DisposeAsync() => db.DisposeAsync();
}
