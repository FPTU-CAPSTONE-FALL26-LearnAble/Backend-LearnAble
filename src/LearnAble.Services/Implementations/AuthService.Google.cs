using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public partial class AuthService
{
    public static readonly TimeSpan GoogleChallengeLifetime = TimeSpan.FromMinutes(5);
    private readonly IGoogleAuthRepository? _googleRepository;
    private readonly IGoogleIdTokenValidator? _googleValidator;
    private readonly bool _googleEnabled;
    private readonly TimeProvider _time;

    public bool GoogleEnabled => _googleEnabled && _googleRepository is not null && _googleValidator is not null;

    public async Task<string> CreateGoogleChallengeAsync(Guid? userId, CancellationToken ct)
    {
        if (!GoogleEnabled)
        {
            throw new InvalidOperationException("Google authentication is disabled.");
        }

        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = _time.GetUtcNow();
        await _googleRepository!.AddChallengeAsync(new GoogleAuthChallenge
        {
            NonceHash = HashNonce(nonce),
            UserId = userId,
            ExpiresAt = now.Add(GoogleChallengeLifetime)
        }, now, ct);
        return nonce;
    }

    public async Task<AuthResultDto?> GoogleLoginAsync(string idToken, string nonce, CancellationToken ct)
    {
        var identity = await VerifyGoogleAsync(idToken, nonce, null, ct);
        if (identity is null || await _googleRepository!.FindUserIdAsync(identity.Subject, ct) is not Guid userId)
        {
            return null;
        }

        await using var transaction = await _refreshTokenRepository.BeginRotationAsync();
        await _refreshTokenRepository.LockUserAsync(userId);
        var user = await _userRepository.GetByIdAsync(userId);
        if (!CanSignInWithGoogle(user))
        {
            return null;
        }

        await StartSessionAsync(user!);
        var result = await IssueTokensAsync(user!);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
        return result;
    }

    public async Task<bool> LinkGoogleAsync(Guid userId, Guid? universityId, long securityVersion, string password,
        string idToken, string nonce, CancellationToken ct)
    {
        var identity = await VerifyGoogleAsync(idToken, nonce, userId, ct);
        if (identity is null)
        {
            return false;
        }

        await using var transaction = await _refreshTokenRepository.BeginRotationAsync();
        await _refreshTokenRepository.LockUserAsync(userId);
        var user = await _userRepository.GetByIdAsync(userId);
        if (user is null || !CanSignInWithGoogle(user) || user.UniversityId != universityId ||
            user.SecurityVersion != securityVersion || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            return false;
        }

        var linked = await _googleRepository!.TryLinkAsync(userId, identity.Subject, ct);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
        return linked;
    }

    private static bool CanSignInWithGoogle(AppUser? user) =>
        user is { Status: UserStatus.Active, MustChangePassword: false } && ValidUniversityAssignment(user);

    private async Task<GoogleIdentity?> VerifyGoogleAsync(string token, string nonce, Guid? userId, CancellationToken ct)
    {
        if (!GoogleEnabled || nonce.Length != 64)
        {
            return null;
        }

        var identity = await _googleValidator!.ValidateAsync(token, ct);
        if (identity is null || !string.Equals(identity.Nonce, nonce, StringComparison.Ordinal))
        {
            return null;
        }

        return await _googleRepository!.ConsumeChallengeAsync(HashNonce(nonce), userId, _time.GetUtcNow(), ct)
            ? identity : null;
    }

    private static string HashNonce(string nonce) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(nonce)));
}
