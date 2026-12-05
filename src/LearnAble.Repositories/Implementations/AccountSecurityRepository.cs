using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class AccountSecurityRepository(LearnAbleDbContext db) : IAccountSecurityRepository
{
    public void AddCredentialEmail(CredentialEmail email) => db.Add(email);
    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid userId, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) return null;
        var transaction = new RepositoryTransaction(await db.Database.BeginTransactionAsync(ct));
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(db, ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={userId} FOR UPDATE", ct);
            return transaction;
        }
        catch { await transaction.DisposeAsync(); throw; }
    }

    public Task<AppUser?> GetAsync(Guid userId, CancellationToken ct) =>
        db.AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.UserId == userId, ct);

    public async Task<bool> HasBusinessDataAsync(Guid userId, CancellationToken ct)
    {
        // Follow model foreign keys, including composite role keys and future user references.
        // Session, audit and import history alone do not prevent correcting a newly created account.
        foreach (var type in db.Model.GetEntityTypes())
        {
            if (type.ClrType == typeof(RefreshToken) || type.ClrType == typeof(AuditLog) || type.ClrType == typeof(AccountImportBatch) || type.ClrType == typeof(AccountImportRow) || type.ClrType == typeof(CredentialEmail)) continue;
            foreach (var fk in type.GetForeignKeys())
            {
                if (fk.PrincipalEntityType.ClrType != typeof(AppUser) &&
                    fk.PrincipalEntityType.ClrType != typeof(StudentProfile) &&
                    fk.PrincipalEntityType.ClrType != typeof(LecturerProfile)) continue;
                var index = fk.PrincipalKey.Properties.ToList().FindIndex(p => p.Name == "UserId");
                if (index < 0) continue;
                var method = typeof(AccountSecurityRepository).GetMethod(nameof(HasReferenceAsync), BindingFlags.Instance | BindingFlags.NonPublic)!.MakeGenericMethod(type.ClrType);
                if (await (Task<bool>)method.Invoke(this, new object[] { fk.Properties[index].Name, userId, ct })!) return true;
            }
        }
        return false;
    }

    private Task<bool> HasReferenceAsync<T>(string property, Guid userId, CancellationToken ct) where T : class
    {
        var parameter = Expression.Parameter(typeof(T), "e");
        var value = Expression.Call(typeof(EF), nameof(EF.Property), new[] { typeof(Guid?) }, parameter, Expression.Constant(property));
        var predicate = Expression.Lambda<Func<T, bool>>(Expression.Equal(value, Expression.Constant((Guid?)userId, typeof(Guid?))), parameter);
        return db.Set<T>().IgnoreQueryFilters().AnyAsync(predicate, ct);
    }

    public async Task SaveAsync(AppUser user, Guid expectedRevision, AccountChange change, Guid actorId, string? reason, CancellationToken ct)
    {
        try { await SaveCoreAsync(user, expectedRevision, change, actorId, reason, ct); }
        catch (DbUpdateConcurrencyException exception)
        { throw new Exceptions.RepositoryException(Exceptions.PersistenceFailure.Concurrency, inner: exception); }
        catch (Exception exception) when (exception is DbUpdateException || exception.GetBaseException() is Npgsql.PostgresException)
        {
            var postgres = exception.GetBaseException() as Npgsql.PostgresException;
            var failure = postgres?.SqlState switch
            {
                "23503" => Exceptions.PersistenceFailure.ForeignKey,
                "23505" => Exceptions.PersistenceFailure.UniqueConstraint,
                "40001" or "40P01" => Exceptions.PersistenceFailure.Concurrency,
                _ => Exceptions.PersistenceFailure.Storage
            };
            throw new Exceptions.RepositoryException(failure, postgres?.ConstraintName, exception);
        }
    }

    private async Task SaveCoreAsync(AppUser user, Guid expectedRevision, AccountChange change, Guid actorId, string? reason, CancellationToken ct)
    {
        if (db.Database.IsRelational())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={actorId} FOR SHARE", ct);
        var original = await GetAsync(user.UserId, ct) ?? throw new UniversityAccessException("Account not found.");
        var actor = await GetAsync(actorId, ct) ?? throw new UniversityAccessException("Account not found.");
        var selfChange = change == AccountChange.ChangePassword && actorId == user.UserId;
        var managed = actor.Role == UserRole.Admin ? original.Role == UserRole.Staff :
            actor.Role == UserRole.Staff && actor.UniversityId == original.UniversityId && original.Role is UserRole.Student or UserRole.Lecturer or UserRole.Examiner;
        if (actor.Status != UserStatus.Active || (!selfChange && !managed) || actor.MustChangePassword && !selfChange)
            throw new UniversityAccessException("This account cannot be managed by the current user.");
        if (change == AccountChange.CorrectRole && (actor.Role != UserRole.Staff || user.Role is not (UserRole.Student or UserRole.Lecturer or UserRole.Examiner) || await HasBusinessDataAsync(user.UserId, ct)))
            throw new UniversityAccessException("Role correction is not allowed for an account with business data.");
        if (db.Database.IsRelational())
        {
            // Role belongs to an alternate key. Update it in SQL while retaining every FK.
            var changed = await db.AppUsers.IgnoreQueryFilters().Where(u => u.UserId == user.UserId && u.Revision == expectedRevision)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, user.Role).SetProperty(u => u.Status, user.Status)
                    .SetProperty(u => u.PasswordHash, user.PasswordHash).SetProperty(u => u.MustChangePassword, user.MustChangePassword)
                    .SetProperty(u => u.SecurityVersion, user.SecurityVersion).SetProperty(u => u.Revision, user.Revision)
                    .SetProperty(u => u.UpdatedAt, user.UpdatedAt), ct);
            if (changed != 1) throw new DbUpdateConcurrencyException();
            if (user.SecurityVersion != original.SecurityVersion)
                await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.UserId == user.UserId && !t.IsRevoked).ExecuteUpdateAsync(s => s.SetProperty(t => t.IsRevoked, true), ct);
        }
        else
        {
            if (user.Role != original.Role) throw new NotSupportedException("Role correction requires a relational database to preserve alternate-key constraints.");
            var tracked = db.AppUsers.Local.SingleOrDefault(u => u.UserId == user.UserId);
            if (tracked is not null) db.Entry(tracked).State = EntityState.Detached;
            db.Attach(user);
            db.Entry(user).State = EntityState.Modified;
            db.Entry(user).Property(u => u.Revision).OriginalValue = expectedRevision;
            if (user.SecurityVersion != original.SecurityVersion)
                foreach (var token in await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.UserId == user.UserId).ToListAsync(ct)) token.IsRevoked = true;
        }
        db.AuditLogs.Add(new AuditLog
        {
            ActorId = actorId, Action = change.ToString(), EntityType = "AccountSecurity", EntityId = user.UserId,
            Changes = JsonSerializer.Serialize(new { universityId = user.UniversityId, reason,
                before = new { role = original.Role.ToString(), status = original.Status.ToString(), original.MustChangePassword, original.SecurityVersion },
                after = new { role = user.Role.ToString(), status = user.Status.ToString(), user.MustChangePassword, user.SecurityVersion } })
        });
        await db.SaveAccountSecurityChangesAsync(actorId, user.UserId, change.ToString(), ct);
    }
}
