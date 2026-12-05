using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Interfaces;

public enum AccountChange { Activate, Deactivate, ResetPassword, ChangePassword, CorrectRole }
public interface IAccountSecurityRepository
{
    void AddCredentialEmail(CredentialEmail email);
    Task<IRepositoryTransaction?> BeginWriteAsync(Guid userId, CancellationToken ct);
    Task<AppUser?> GetAsync(Guid userId, CancellationToken ct);
    Task<bool> HasBusinessDataAsync(Guid userId, CancellationToken ct);
    Task SaveAsync(AppUser user, Guid expectedRevision, AccountChange change, Guid actorId, string? reason, CancellationToken ct);
}
