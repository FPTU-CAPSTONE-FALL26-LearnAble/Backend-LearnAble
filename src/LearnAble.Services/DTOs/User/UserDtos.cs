using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record UserDto(
    Guid UserId,
    Guid UniversityId,
    string UserCode,
    string Email,
    string FullName,
    string? Phone,
    DateOnly? DateOfBirth,
    string? Gender,
    UserRole Role,
    UserStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid Revision = default
);
public record CreateUserRequest(
    string FullName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Phone,
    string Email,
    string UserCode,
    string Password,
    UserRole Role,
    Guid UniversityId = default
);
public record UpdateUserRequest(string FullName, DateOnly? DateOfBirth, string? Gender, string? Phone);
