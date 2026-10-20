namespace LearnAble.BE.API.Models.ResponseModel;

public class AuthResponseModel
{
    public Guid UniversityId { get; set; }
    public bool IsSuperAdmin { get; set; }
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAt { get; set; }
}

public class CurrentUserResponseModel
{
    public Guid UniversityId { get; set; }
    public bool IsSuperAdmin { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}
