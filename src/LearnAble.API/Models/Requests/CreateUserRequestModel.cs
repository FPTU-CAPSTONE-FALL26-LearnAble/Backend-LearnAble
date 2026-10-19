using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class CreateUserRequestModel
{
    public Guid UniversityId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Phone { get; set; }
    public string Email { get; set; } = string.Empty;
    public string UserCode { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Student;
}
