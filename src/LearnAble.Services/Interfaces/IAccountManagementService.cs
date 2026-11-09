using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;
public interface IAccountManagementService
{
    Task<AccountStateDto> ActivateAsync(Guid id, Guid revision, CancellationToken ct);
    Task<AccountStateDto> DeactivateAsync(Guid id, CancellationToken ct);
    Task<AccountStateDto> ResetPasswordAsync(Guid id, ResetPasswordRequest request, Guid revision, CancellationToken ct);
    Task<AccountStateDto> CorrectRoleAsync(Guid id, CorrectUserRoleRequest request, Guid revision, CancellationToken ct);
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct);
}
