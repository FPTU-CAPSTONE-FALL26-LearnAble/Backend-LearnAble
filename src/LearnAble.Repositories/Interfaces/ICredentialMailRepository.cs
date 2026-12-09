using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Interfaces;

public interface ICredentialMailRepository
{
    Task<IRepositoryTransaction?> BeginUserAsync(Guid userId, CancellationToken ct);
    Task<AppUser?> FindUserAsync(string email, CancellationToken ct);
    Task<AppUser?> UserAsync(Guid id, CancellationToken ct);
    Task<CredentialEmail?> LatestRecoveryAsync(Guid userId, CancellationToken ct);
    Task<int> RecentRecoveryCountAsync(Guid userId, DateTimeOffset since, CancellationToken ct);
    Task<CredentialEmail?> LatestEmailAsync(Guid userId, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    Task ResetAsync(AppUser user, CredentialEmail email, DateTimeOffset now, CancellationToken ct);
    Task<CredentialEmail?> ClaimAsync(DateTimeOffset now, CancellationToken ct);
    Task<bool> IsCurrentAsync(CredentialEmail email, DateTimeOffset now, CancellationToken ct);
    Task<CredentialEmailValidationResult> ValidateAsync(CredentialEmail email, DateTimeOffset now, CancellationToken ct);
    Task CompleteAsync(CredentialEmail email, string status, DateTimeOffset now, string? messageId, CancellationToken ct);
    Task PurgeAsync(DateTimeOffset now, CancellationToken ct);
}
