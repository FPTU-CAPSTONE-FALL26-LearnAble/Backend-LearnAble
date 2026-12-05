using System.ComponentModel.DataAnnotations;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class ForgotPasswordRequestModel
{
    [Required, EmailAddress, MaxLength(255)] public string Email { get; set; } = "";
}
