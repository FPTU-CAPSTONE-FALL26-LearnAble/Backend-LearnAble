using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public partial class AuthService : IAuthService
{
    private readonly IAuthenticationRepository<AppUser> _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly JwtSettings _jwtSettings;

    public AuthService(
        IAuthenticationRepository<AppUser> userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IOptions<JwtSettings> jwtSettings,
        IGoogleAuthRepository? googleRepository = null,
        IGoogleIdTokenValidator? googleValidator = null,
        IOptions<GoogleAuthSettings>? googleSettings = null,
        TimeProvider? time = null,
        IFaceSignInRepository? faceRepository = null,
        IFaceSignInService? faceService = null,
        IOptions<FaceSignInSettings>? faceSettings = null
    )
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _jwtSettings = jwtSettings.Value;
        _googleRepository = googleRepository;
        _googleValidator = googleValidator;
        _googleEnabled = googleSettings?.Value.Enabled == true;
        _time = time ?? TimeProvider.System;
        _faceRepository = faceRepository;
        _faceService = faceService;
        _faceSettings = faceSettings?.Value ?? new FaceSignInSettings();
    }

    public async Task<AuthResultDto?> LoginAsync(LoginRequest request)
    {
        var identifier = request.Identifier.Trim();
        var matches = identifier.Contains('@') ? await _userRepository.FindAsync(u => u.Email.ToLower() == identifier.ToLower()) : await _userRepository.FindAsync(u => u.UserCode == identifier);
        var user = matches.FirstOrDefault();
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return null;
        }

        if (user.Status != UserStatus.Active || !ValidUniversityAssignment(user))
        {
            return null;
        }

        await using var transaction = await _refreshTokenRepository.BeginRotationAsync();
        await _refreshTokenRepository.LockUserAsync(user.UserId);
        // Re-read after the account lock: reset and token issuance must serialize.
        var current = await _userRepository.GetByIdAsync(user.UserId);
        if (current is null || current.Status != UserStatus.Active || !ValidUniversityAssignment(current) || !BCrypt.Net.BCrypt.Verify(request.Password, current.PasswordHash)) return null;
        await StartSessionAsync(current);
        var result = await IssueTokensAsync(current);
        if (transaction is not null) await transaction.CommitAsync();
        return result;
    }

    public async Task<AuthResultDto?> RefreshTokenAsync(RefreshTokenRequest request)
    {
        var ownerId = await _refreshTokenRepository.FindTokenUserIdAsync(request.RefreshToken);
        if (!ownerId.HasValue) return null;
        await using var transaction = await _refreshTokenRepository.BeginRotationAsync();
        await _refreshTokenRepository.LockUserAsync(ownerId.Value);
        var storedToken = await _refreshTokenRepository.GetForRotationAsync(request.RefreshToken);
        if (storedToken is null || storedToken.IsRevoked || storedToken.ExpiresAt < DateTime.UtcNow)
        {
            return null;
        }

        var user = await _userRepository.GetByIdAsync(storedToken.UserId);
        if (user is null || user.Status != UserStatus.Active || !ValidUniversityAssignment(user))
        {
            return null;
        }

        if (storedToken.SessionId != user.ActiveSessionId) return null;

        // Rotate: Revoke the old token immediately upon issuing a new one, preventing the same refresh token from being used multiple times.
        storedToken.IsRevoked = true;
        _refreshTokenRepository.Update(storedToken);
        var result = await IssueTokensAsync(user);
        if (transaction is not null)
        {
            await transaction.CommitAsync();
        }

        return result;
    }

    public async Task<bool> LogoutAsync(LogoutRequest request)
    {
        var ownerId = await _refreshTokenRepository.FindTokenUserIdAsync(request.RefreshToken);
        if (!ownerId.HasValue) return false;
        await using var transaction = await _refreshTokenRepository.BeginRotationAsync();
        await _refreshTokenRepository.LockUserAsync(ownerId.Value);
        var storedToken = await _refreshTokenRepository.GetForRotationAsync(request.RefreshToken);
        if (storedToken is null)
        {
            return false;
        }

        var user = await _userRepository.GetByIdAsync(storedToken.UserId);
        if (user is not null && user.ActiveSessionId == storedToken.SessionId)
        {
            user.ActiveSessionId = Guid.NewGuid();
            await _refreshTokenRepository.SetActiveSessionAsync(user.UserId, user.ActiveSessionId.Value);
        }
        storedToken.IsRevoked = true;
        _refreshTokenRepository.Update(storedToken);
        await _refreshTokenRepository.SaveChangesAsync();
        if (transaction is not null) await transaction.CommitAsync();
        return true;
    }

    private async Task<AuthResultDto> IssueTokensAsync(AppUser user)
    {
        var accessToken = _jwtService.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, user.SecurityVersion, user.MustChangePassword, user.ActiveSessionId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var accessTokenExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpiryMinutes);
        var refreshToken = new RefreshToken
        {
            Token = refreshTokenValue,
            UserId = user.UserId,
            SessionId = user.ActiveSessionId,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
            IsRevoked = false
        };
        await _refreshTokenRepository.AddAsync(refreshToken);
        await _refreshTokenRepository.SaveChangesAsync();
        return new AuthResultDto(accessToken, refreshTokenValue, accessTokenExpiresAt, user.UniversityId, user.Role.ToString(), user.MustChangePassword);
    }

    private static bool ValidUniversityAssignment(AppUser user) => user.Role == UserRole.Admin
        ? user.UniversityId is null || user.UniversityId != Guid.Empty
        : user.UniversityId is { } universityId && universityId != Guid.Empty;

    private async Task StartSessionAsync(AppUser user)
    {
        user.ActiveSessionId = Guid.NewGuid();
        await _refreshTokenRepository.SetActiveSessionAsync(user.UserId, user.ActiveSessionId.Value);
    }
}
