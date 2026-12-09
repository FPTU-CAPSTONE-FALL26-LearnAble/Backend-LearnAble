using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class PasswordRecoveryService(ICredentialMailRepository repository, ICredentialEmailService mail, TimeProvider time)
{
    public async Task RequestAsync(string email, CancellationToken ct)
    {
        var password = GeneratedPassword.Create();
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
        var found = await repository.FindUserAsync(email.Trim().ToLowerInvariant(), ct);
        if (found is null) { return; }
        await using var transaction = await repository.BeginUserAsync(found.UserId, ct);
        var user = await repository.UserAsync(found.UserId, ct);
        if (user is null || user.Status != UserStatus.Active ||
            user.Role != UserRole.Admin && user.University?.Status != UniversityStatus.Active) { return; }
        var now = time.GetUtcNow();
        var latest = await repository.LatestRecoveryAsync(user.UserId, ct);
        if (latest?.CreatedAt > now.AddMinutes(-1) || await repository.RecentRecoveryCountAsync(user.UserId, now.AddHours(-1), ct) >= 5) { return; }
        user.PasswordHash = passwordHash;
        user.MustChangePassword = false; user.SecurityVersion++; user.Revision = Guid.NewGuid(); user.UpdatedAt = now;
        await repository.ResetAsync(user, mail.Create(user, password, "PasswordRecovery"), now, ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
    }
}
