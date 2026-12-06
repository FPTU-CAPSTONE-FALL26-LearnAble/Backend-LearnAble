namespace LearnAble.BE.Services.DTOs;

public sealed record CurrentUserUniversityDto(Guid UniversityId, string Code, string Name, string ShortName, string? LogoUrl);
public sealed record CurrentUserDto(Guid UserId, Guid UniversityId, string UserCode, string FullName, string Email,
    string Role, bool MustChangePassword, string Status, string? Phone, DateOnly? DateOfBirth, string? Gender,
    CurrentUserUniversityDto University, StudentPhotoDto? Photo, bool GoogleLinked);
