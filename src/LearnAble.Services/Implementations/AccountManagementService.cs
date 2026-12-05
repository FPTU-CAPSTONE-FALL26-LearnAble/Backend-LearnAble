using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;
namespace LearnAble.BE.Services.Implementations;

public sealed class AccountManagementService(IAccountSecurityRepository repository, IUniversityAccessContext access, ICredentialEmailService? mail = null) : IAccountManagementService
{
    public Task<AccountStateDto> ActivateAsync(Guid id, Guid revision, CancellationToken ct) =>
        ChangeAsync(id, revision, AccountChange.Activate, null, null, null, ct);
    public Task<AccountStateDto> DeactivateAsync(Guid id, CancellationToken ct) =>
        ChangeAsync(id, null, AccountChange.Deactivate, null, null, null, ct);
    public Task<AccountStateDto> ResetPasswordAsync(Guid id, ResetPasswordRequest request, Guid revision, CancellationToken ct)
    {
        ValidateReason(request.Reason);
        return ChangeAsync(id, revision, AccountChange.ResetPassword, GeneratedPassword.Create(), null, request.Reason.Trim(), ct);
    }
    public Task<AccountStateDto> CorrectRoleAsync(Guid id, CorrectUserRoleRequest request, Guid revision, CancellationToken ct)
    {
        ValidateReason(request.Reason);
        if (request.Role is not (Enums.UserRole.Student or Enums.UserRole.Lecturer or Enums.UserRole.Examiner))
            throw Error(StaffManagementError.Forbidden, "ROLE_CHANGE_NOT_ALLOWED", "Only Student, Lecturer and Examiner roles can be corrected.");
        return ChangeAsync(id, revision, AccountChange.CorrectRole, null, EnumMapping.ToPersistence(request.Role), request.Reason.Trim(), ct);
    }
    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        ValidatePassword(request.NewPassword);
        var id = access.UserId ?? throw new AccessDeniedException("Sign in first.");
        await using var transaction = await repository.BeginWriteAsync(id, ct);
        var user = await repository.GetAsync(id, ct) ?? throw new AccessDeniedException("Account not found.");
        if (user.Status != UserStatus.Active || !BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            throw Error(StaffManagementError.InvalidRequest, "CURRENT_PASSWORD_INCORRECT", "Current password is incorrect.");
        if (BCrypt.Net.BCrypt.Verify(request.NewPassword, user.PasswordHash))
            throw new InvalidRequestException("New password must differ from the current password.");
        var revision = user.Revision;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        user.SecurityVersion++;
        user.Revision = Guid.NewGuid();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await repository.SaveAsync(user, revision, AccountChange.ChangePassword, id, null, ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }
    private async Task<AccountStateDto> ChangeAsync(Guid id, Guid? expected, AccountChange change, string? password, UserRole? role, string? reason, CancellationToken ct)
    {
        await using var transaction = await repository.BeginWriteAsync(id, ct);
        var actorId = access.UserId ?? throw new AccessDeniedException("Sign in first.");
        var actor = await repository.GetAsync(actorId, ct) ?? throw new AccessDeniedException("Account not found.");
        var user = await repository.GetAsync(id, ct);
        if (user is null || actor.Role != UserRole.Admin && user.UniversityId != access.UniversityId)
            throw Error(StaffManagementError.NotFound, "USER_NOT_FOUND", "User not found.");
        var managed = actor.Role == UserRole.Admin ? user.Role == UserRole.Staff : actor.Role == UserRole.Staff && user.Role is UserRole.Student or UserRole.Lecturer or UserRole.Examiner;
        if (!managed || change == AccountChange.CorrectRole && actor.Role != UserRole.Staff)
            throw new AccessDeniedException("Admin manages Staff; Staff manages Student, Lecturer and Examiner accounts in their university.");
        if (expected.HasValue && user.Revision != expected.Value)
            throw Error(StaffManagementError.PreconditionFailed, "USER_CHANGED", "Account changed. Reload and retry.");
        if (change == AccountChange.CorrectRole && await repository.HasBusinessDataAsync(id, ct))
            throw Error(StaffManagementError.Conflict, "ROLE_CHANGE_NOT_ALLOWED", "An account with a profile or business data cannot change role.");
        if (change == AccountChange.Activate && user.Status == UserStatus.Active || change == AccountChange.Deactivate && user.Status == UserStatus.Inactive || change == AccountChange.CorrectRole && user.Role == role)
            return Map(user);
        var revision = user.Revision;
        switch (change)
        {
            case AccountChange.Activate: user.Status = UserStatus.Active; break;
            case AccountChange.Deactivate: user.Status = UserStatus.Inactive; break;
            case AccountChange.ResetPassword:
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password!);
                user.MustChangePassword = false;
                break;
            case AccountChange.CorrectRole: user.Role = role!.Value; break;
        }
        user.SecurityVersion++;
        user.Revision = Guid.NewGuid();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        if (change == AccountChange.ResetPassword && mail is not null) { repository.AddCredentialEmail(mail.Create(user, password!, "PasswordReset")); }
        await repository.SaveAsync(user, revision, change, actorId, reason, ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(user);
    }
    private static AccountStateDto Map(AppUser u) => new(u.UserId, EnumMapping.ToContract(u.Role), EnumMapping.ToContract(u.Status), u.MustChangePassword, u.Revision);
    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || Encoding.UTF8.GetByteCount(password) > 72 || password.Any(char.IsControl))
            throw new InvalidRequestException("Password must contain at least 8 characters, at most 72 UTF-8 bytes, and no control characters.");
    }
    private static void ValidateReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) throw new InvalidRequestException("Reason is required and must be at most 500 characters.");
    }
    private static StaffManagementException Error(StaffManagementError error, string code, string message) => new(error, code, message);
}
