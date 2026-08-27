using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record UserDto(
    Guid UserId,
    string FullName,
    DateOnly Dob,
    string Gender,
    string PhoneNumber,
    string Address,
    string Email,
    string UserCode,
    string UserName,
    UserRole Role,
    UserStatus Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public record CreateUserRequest(
    string FullName,
    DateOnly Dob,
    string Gender,
    string PhoneNumber,
    string Address,
    string Email,
    string UserCode,
    string UserName,
    string Password,
    UserRole Role);

public record UpdateUserRequest(
    string FullName,
    DateOnly Dob,
    string Gender,
    string PhoneNumber,
    string Address);
