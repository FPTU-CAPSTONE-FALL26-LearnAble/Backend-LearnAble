namespace LearnAble.BE.Services.DTOs.User;

public record UserDto(Guid Id, string FullName, string Email, string Role, bool IsDisabilitySupportEnabled);

public record CreateUserRequest(string FullName, string Email, string Password, bool IsDisabilitySupportEnabled);

public record UpdateUserRequest(string FullName, bool IsDisabilitySupportEnabled);
