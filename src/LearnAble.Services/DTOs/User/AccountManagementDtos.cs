using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.Services.DTOs;
public record ResetPasswordRequest(string TemporaryPassword, string Reason);
public record CorrectUserRoleRequest(UserRole Role, string Reason);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public record AccountStateDto(Guid UserId, UserRole Role, UserStatus Status, bool MustChangePassword, Guid Revision);
