using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record UserDto(
    Guid UserId,
    string UserCode,
    string Email,
    string FullName,
    string? Phone,
    DateOnly? DateOfBirth,
    string? Gender,
    UserRole Role,
    UserStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateUserRequest(
    string FullName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Phone,
    string Email,
    string UserCode,
    string Password,
    UserRole Role);

public record UpdateUserRequest(
    string FullName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Phone);
