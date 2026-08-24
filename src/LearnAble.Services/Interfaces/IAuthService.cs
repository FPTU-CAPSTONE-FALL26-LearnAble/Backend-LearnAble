using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IAuthService
{
    Task<AuthResultDto?> LoginAsync(LoginRequest request);
    Task<AuthResultDto?> RefreshTokenAsync(RefreshTokenRequest request);
    Task<bool> LogoutAsync(LogoutRequest request);
}
