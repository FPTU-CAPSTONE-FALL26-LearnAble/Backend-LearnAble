using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IAuthService
{
    Task<AuthResultDto?> ConfirmFaceAsync(string ticket, string clientIp, CancellationToken ct);
    Task<AuthResultDto?> ConfirmWebFaceAsync(string ticket, string clientIp, CancellationToken ct);
    Task<AuthResultDto?> LoginAsync(LoginRequest request);
    Task<AuthResultDto?> RefreshTokenAsync(RefreshTokenRequest request);
    Task<bool> LogoutAsync(LogoutRequest request);
    bool GoogleEnabled { get; }
    Task<string> CreateGoogleChallengeAsync(Guid? userId, CancellationToken ct);
    Task<AuthResultDto?> GoogleLoginAsync(string idToken, string nonce, CancellationToken ct);
    Task<bool> LinkGoogleAsync(Guid userId, Guid? universityId, long securityVersion, string password,
        string idToken, string nonce, CancellationToken ct);
}
