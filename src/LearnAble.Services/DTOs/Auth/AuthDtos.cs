namespace LearnAble.BE.Services.DTOs;

public record LoginRequest(string Identifier, string Password);

public record RefreshTokenRequest(string RefreshToken);

public record LogoutRequest(string RefreshToken);

public record AuthResultDto(string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAt, Guid? UniversityId, string Role, bool MustChangePassword = false);
