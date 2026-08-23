using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Services.DTOs;

public record UserDto(
    Guid UserId,
    string UserName,
    DateOnly Dob,
    string Gender,
    string PhoneNumber,
    string Address,
    string Email,
    UserRole Role,
    UserStatus Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public record CreateUserRequest(
    string UserName,
    DateOnly Dob,
    string Gender,
    string PhoneNumber,
    string Address,
    string Email,
    string Password,
    UserRole Role);

public record UpdateUserRequest(
    string UserName,
    DateOnly Dob,
    string Gender,
    string PhoneNumber,
    string Address);
