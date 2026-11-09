using System.ComponentModel.DataAnnotations;
using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.RequestModel;
public sealed class ResetPasswordRequestModel
{
    [Required] public string TemporaryPassword { get; set; } = "";
    [Required, MaxLength(500)] public string Reason { get; set; } = "";
}
public sealed class CorrectUserRoleRequestModel
{
    [Required] public UserRole? Role { get; set; }
    [Required, MaxLength(500)] public string Reason { get; set; } = "";
}
public sealed class ChangePasswordRequestModel
{
    [Required] public string CurrentPassword { get; set; } = "";
    [Required] public string NewPassword { get; set; } = "";
}
