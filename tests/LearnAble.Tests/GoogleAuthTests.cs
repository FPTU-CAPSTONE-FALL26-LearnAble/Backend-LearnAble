using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class GoogleAuthTests
{
    private const string Password = "local-test-password";
    private const string Subject = "google-subject";
    private static readonly string Nonce = new('A', 64);

    private readonly AppUser _user = new()
    {
        UserId = Guid.NewGuid(),
        UniversityId = Guid.NewGuid(),
        Role = UserRole.Examiner,
        Status = UserStatus.Active,
        SecurityVersion = 4,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4)
    };
    private readonly Mock<IGoogleAuthRepository> _google = new();
    private readonly Mock<IGoogleIdTokenValidator> _validator = new();
    private readonly Mock<IAuthenticationRepository<AppUser>> _users = new();
    private readonly Mock<IRefreshTokenRepository> _refresh = new();
    private readonly AuthService _service;

    public GoogleAuthTests()
    {
        _users.Setup(x => x.GetByIdAsync(_user.UserId)).ReturnsAsync(_user);
        _validator.Setup(x => x.ValidateAsync("valid-token", default)).ReturnsAsync(new GoogleIdentity(Subject, Nonce));
        var jwt = new Mock<IJwtService>();
        jwt.Setup(x => x.GenerateAccessToken(_user.UserId, _user.FullName, _user.Email, "Examiner",
            _user.UniversityId, 4, false, It.IsAny<Guid?>())).Returns("learnable-access");
        jwt.Setup(x => x.GenerateRefreshToken()).Returns("learnable-refresh");
        _service = new AuthService(_users.Object, _refresh.Object, jwt.Object, Options.Create(new JwtSettings()),
            _google.Object, _validator.Object, Options.Create(new GoogleAuthSettings { Enabled = true }));
    }

    [Fact]
    public async Task LoginUsesLinkedAccountAndRejectsReplay()
    {
        _user.ActiveSessionId = Guid.NewGuid();
        var previousSession = _user.ActiveSessionId;
        _google.SetupSequence(x => x.ConsumeChallengeAsync(It.IsAny<string>(), null, It.IsAny<DateTimeOffset>(), default))
            .ReturnsAsync(true).ReturnsAsync(false);
        _google.Setup(x => x.FindUserIdAsync(Subject, default)).ReturnsAsync(_user.UserId);

        var result = await _service.GoogleLoginAsync("valid-token", Nonce, default);
        Assert.NotNull(result);
        Assert.Equal("learnable-access", result.AccessToken);
        Assert.Equal("Examiner", result.Role);
        Assert.Equal(_user.UniversityId, result.UniversityId);
        Assert.NotEqual(previousSession, _user.ActiveSessionId);
        Assert.Null(await _service.GoogleLoginAsync("valid-token", Nonce, default));
        _refresh.Verify(x => x.AddAsync(It.IsAny<RefreshToken>()), Times.Once);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task LoginRejectsUnlinkedLockedAndPasswordResetAccounts(bool linked, bool locked, bool mustChangePassword)
    {
        _google.Setup(x => x.ConsumeChallengeAsync(It.IsAny<string>(), null, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(true);
        _google.Setup(x => x.FindUserIdAsync(Subject, default)).ReturnsAsync(linked ? _user.UserId : (Guid?)null);
        _user.Status = locked ? UserStatus.Inactive : UserStatus.Active;
        _user.MustChangePassword = mustChangePassword;

        Assert.Null(await _service.GoogleLoginAsync("valid-token", Nonce, default));
        _refresh.Verify(x => x.AddAsync(It.IsAny<RefreshToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginRejectsTokenFromDifferentBrowserChallenge()
    {
        Assert.Null(await _service.GoogleLoginAsync("valid-token", new string('B', 64), default));
        _google.Verify(x => x.ConsumeChallengeAsync(It.IsAny<string>(), It.IsAny<Guid?>(),
            It.IsAny<DateTimeOffset>(), default), Times.Never);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task LinkRequiresCurrentPasswordAndAvailableGoogleIdentity(bool correctPassword, bool available, bool expected)
    {
        _google.Setup(x => x.ConsumeChallengeAsync(It.IsAny<string>(), _user.UserId, It.IsAny<DateTimeOffset>(), default))
            .ReturnsAsync(true);
        _google.Setup(x => x.TryLinkAsync(_user.UserId, Subject, default)).ReturnsAsync(available);

        Assert.Equal(expected, await _service.LinkGoogleAsync(_user.UserId, _user.UniversityId,
            _user.SecurityVersion, correctPassword ? Password : "wrong", "valid-token", Nonce, default));
        _google.Verify(x => x.TryLinkAsync(_user.UserId, Subject, default), correctPassword ? Times.Once : Times.Never);
    }
}
