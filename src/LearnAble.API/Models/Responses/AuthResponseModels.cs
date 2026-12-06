namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record GoogleChallengeResponseModel(string Nonce);

public class AuthResponseModel
{
    public bool MustChangePassword { get; set; }
    public string Role { get; set; } = string.Empty;
    public Guid UniversityId { get; set; }
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAt { get; set; }
}

public class CurrentUserResponseModel
{
    public string UserCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public CurrentUserUniversityResponseModel University { get; set; } = null!;
    public StudentPhotoResponseModel? Photo { get; set; }
    public bool GoogleLinked { get; set; }
    public Guid UniversityId { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool MustChangePassword { get; set; }
    public string Role { get; set; } = string.Empty;
}

public sealed record CurrentUserUniversityResponseModel(Guid UniversityId, string Code, string Name, string ShortName, string? LogoUrl);
