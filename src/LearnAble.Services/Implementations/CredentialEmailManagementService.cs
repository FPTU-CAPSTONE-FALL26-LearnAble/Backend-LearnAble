using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Implementations;

public sealed class CredentialEmailManagementService(ICredentialMailRepository repository, IUniversityAccessContext actor, TimeProvider time)
{
    public async Task<CredentialDeliveryDto?> GetAsync(Guid id, bool retry, CancellationToken ct)
    {
        await using var transaction = await repository.BeginUserAsync(id, ct);
        var user = await repository.UserAsync(id, ct);
        var manager = actor.UserId.HasValue ? await repository.UserAsync(actor.UserId.Value, ct) : null;
        if (manager is null || manager.Status != Repositories.Enums.UserStatus.Active || manager.MustChangePassword ||
            manager.SecurityVersion != actor.SecurityVersion || manager.Role.ToString() != actor.Role)
        { throw new AccessDeniedException("An active management session is required."); }
        if (user is null || !(manager.Role == Repositories.Enums.UserRole.Admin && user.Role == Repositories.Enums.UserRole.Staff ||
            manager.Role == Repositories.Enums.UserRole.Staff && user.UniversityId == manager.UniversityId &&
            user.Role is Repositories.Enums.UserRole.Student or Repositories.Enums.UserRole.Lecturer or Repositories.Enums.UserRole.Examiner))
        { throw new EntityNotFoundException("User", id); }
        var email = await repository.LatestEmailAsync(id, ct);
        if (retry)
        {
            if (email is null || email.EncryptedPayload is null || email.ExpiresAt <= time.GetUtcNow() || email.SecurityVersion != user.SecurityVersion ||
                email.Recipient != user.Email || email.Status is not ("Pending" or "Failed") || email.NextAttemptAt > time.GetUtcNow() && email.Status == "Pending")
            { throw new InvalidRequestException("Email cannot be retried yet or its credential is no longer available. Use an authorized password reset if needed."); }
            email.Status = "Pending"; email.Attempts = 0; email.NextAttemptAt = time.GetUtcNow().AddMinutes(1); email.LeaseId = Guid.NewGuid();
            await repository.SaveAsync(ct);
        }
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return email is null ? null : new(email.Status, email.Attempts, email.CreatedAt, email.SentAt);
    }
}
