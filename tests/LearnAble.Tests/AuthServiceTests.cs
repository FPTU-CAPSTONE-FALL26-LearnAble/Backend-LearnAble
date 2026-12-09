using System.Linq.Expressions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public partial class AuthServiceTests
{
    private const string Password = "password123";

    private static AppUser CreateUser(UserStatus status = UserStatus.Active) => new()
    {
        UniversityId = Guid.NewGuid(),
        FullName = "Nguyen Van A",
        Email = "a@learnable.edu.vn",
        UserCode = "SE0001",
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password),
        Role = UserRole.Student,
        Status = status
    };

    private static AuthService CreateService(
        Mock<IAuthenticationRepository<AppUser>> userRepository,
        Mock<IRefreshTokenRepository> refreshTokenRepository,
        Mock<IJwtService> jwtService)
    {
        var settings = Options.Create(new JwtSettings
        {
            AccessTokenExpiryMinutes = 15,
            RefreshTokenExpiryDays = 7
        });

        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        refreshTokenRepository.Setup(repository => repository.FindTokenUserIdAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault()?.UserId);
        if (!userRepository.Setups.Any(setup => setup.Expression.ToString().Contains("GetByIdAsync")))
            userRepository.Setup(repository => repository.GetByIdAsync(It.IsAny<Guid>()))
                .Returns(async (Guid id) => (await userRepository.Object.FindAsync(item => item.UserId == id)).FirstOrDefault());
        return new AuthService(userRepository.Object, refreshTokenRepository.Object, jwtService.Object, settings);
    }

    [Fact]
    public async Task LoginAsync_Should_Login_With_Email_And_Issue_Tokens()
    {
        var user = CreateUser();
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        userRepository
            .Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>()))
            .ReturnsAsync(new[] { user });
        jwtService.Setup(service => service.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, user.SecurityVersion, user.MustChangePassword, It.IsAny<Guid?>()))
            .Returns("access-token");
        jwtService.Setup(service => service.GenerateRefreshToken()).Returns("refresh-token");

        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.LoginAsync(new LoginRequest($" {user.Email} ", Password));

        Assert.NotNull(result);
        Assert.Equal(user.UniversityId, result.UniversityId);
        Assert.Equal("access-token", result.AccessToken);
        Assert.Equal("refresh-token", result.RefreshToken);
        refreshTokenRepository.Verify(repository => repository.AddAsync(It.Is<RefreshToken>(token =>
            token.UserId == user.UserId && token.Token == "refresh-token" && !token.IsRevoked)), Times.Once);
        refreshTokenRepository.Verify(repository => repository.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_Should_Login_With_UserCode()
    {
        var user = CreateUser();
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        userRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>()))
            .ReturnsAsync(new[] { user });
        jwtService.Setup(service => service.GenerateAccessToken(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>()))
            .Returns("access-token");
        jwtService.Setup(service => service.GenerateRefreshToken()).Returns("refresh-token");

        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.LoginAsync(new LoginRequest(user.UserCode, Password));

        Assert.NotNull(result);
        userRepository.Verify(repository => repository.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>()), Times.Exactly(2));
    }

    [Theory]
    [InlineData("wrong-password")]
    [InlineData("")]
    public async Task LoginAsync_Should_Return_Null_When_Credentials_Are_Invalid(string password)
    {
        var user = CreateUser();
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        userRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>()))
            .ReturnsAsync(new[] { user });
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.LoginAsync(new LoginRequest(user.Email, password));

        Assert.Null(result);
        refreshTokenRepository.Verify(repository => repository.AddAsync(It.IsAny<RefreshToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_Should_Return_Null_When_User_Is_Inactive()
    {
        var user = CreateUser(UserStatus.Inactive);
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        userRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>()))
            .ReturnsAsync(new[] { user });
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.LoginAsync(new LoginRequest(user.Email, Password));

        Assert.Null(result);
        refreshTokenRepository.Verify(repository => repository.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_Should_Revoke_Old_Token_And_Issue_New_Tokens()
    {
        var user = CreateUser();
        var oldToken = new RefreshToken
        {
            Token = "old-refresh-token",
            UserId = user.UserId,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        };
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        refreshTokenRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync(new[] { oldToken });
        userRepository.Setup(repository => repository.GetByIdAsync(user.UserId)).ReturnsAsync(user);
        jwtService.Setup(service => service.GenerateAccessToken(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>()))
            .Returns("new-access-token");
        jwtService.Setup(service => service.GenerateRefreshToken()).Returns("new-refresh-token");
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.RefreshTokenAsync(new RefreshTokenRequest(oldToken.Token));

        Assert.NotNull(result);
        Assert.Equal(user.UniversityId, result.UniversityId);
        jwtService.Verify(service => service.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, user.SecurityVersion, user.MustChangePassword, user.ActiveSessionId), Times.Once);
        Assert.Equal("new-refresh-token", result.RefreshToken);
        Assert.True(oldToken.IsRevoked);
        refreshTokenRepository.Verify(repository => repository.Update(oldToken), Times.Once);
        refreshTokenRepository.Verify(repository => repository.AddAsync(It.Is<RefreshToken>(token => token.Token == "new-refresh-token")), Times.Once);
        refreshTokenRepository.Verify(repository => repository.SaveChangesAsync(), Times.Once);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task RefreshTokenAsync_Should_Return_Null_When_Token_Is_Invalid(bool isRevoked, bool isExpired)
    {
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        var token = new RefreshToken
        {
            Token = "refresh-token",
            ExpiresAt = isExpired ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddMinutes(1),
            IsRevoked = isRevoked
        };
        refreshTokenRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync(new[] { token });
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.RefreshTokenAsync(new RefreshTokenRequest(token.Token));

        Assert.Null(result);
        userRepository.Verify(repository => repository.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
        refreshTokenRepository.Verify(repository => repository.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_Should_Return_Null_When_User_Does_Not_Exist()
    {
        var token = new RefreshToken { Token = "refresh-token", ExpiresAt = DateTime.UtcNow.AddMinutes(5) };
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        refreshTokenRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync(new[] { token });
        userRepository.Setup(repository => repository.GetByIdAsync(token.UserId)).ReturnsAsync((AppUser?)null);
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.RefreshTokenAsync(new RefreshTokenRequest(token.Token));

        Assert.Null(result);
        refreshTokenRepository.Verify(repository => repository.Update(It.IsAny<RefreshToken>()), Times.Never);
    }

    [Fact]
    public async Task LogoutAsync_Should_Revoke_Existing_Token()
    {
        var token = new RefreshToken { Token = "refresh-token" };
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        refreshTokenRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync(new[] { token });
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.LogoutAsync(new LogoutRequest(token.Token));

        Assert.True(result);
        Assert.True(token.IsRevoked);
        refreshTokenRepository.Verify(repository => repository.Update(token), Times.Once);
        refreshTokenRepository.Verify(repository => repository.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task LogoutAsync_Should_Return_False_When_Token_Does_Not_Exist()
    {
        var userRepository = new Mock<IAuthenticationRepository<AppUser>>();
        var refreshTokenRepository = new Mock<IRefreshTokenRepository>();
        var jwtService = new Mock<IJwtService>();
        refreshTokenRepository.Setup(repository => repository.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync(Array.Empty<RefreshToken>());
        refreshTokenRepository.Setup(repository => repository.GetForRotationAsync(It.IsAny<string>()))
            .Returns(async (string token) => (await refreshTokenRepository.Object.FindAsync(item => item.Token == token)).FirstOrDefault());
        var service = CreateService(userRepository, refreshTokenRepository, jwtService);

        var result = await service.LogoutAsync(new LogoutRequest("missing-token"));

        Assert.False(result);
        refreshTokenRepository.Verify(repository => repository.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_Rejects_Deactivated_User()
    {
        var user = CreateUser(UserStatus.Inactive);
        var users = new Mock<IAuthenticationRepository<AppUser>>();
        var tokens = new Mock<IRefreshTokenRepository>();
        var jwt = new Mock<IJwtService>();
        tokens.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync(new[] { new RefreshToken { Token = "old", UserId = user.UserId, SessionId = user.ActiveSessionId, ExpiresAt = DateTime.UtcNow.AddMinutes(5) } });
        users.Setup(r => r.GetByIdAsync(user.UserId)).ReturnsAsync(user);
        var result = await CreateService(users, tokens, jwt).RefreshTokenAsync(new RefreshTokenRequest("old"));
        Assert.Null(result);
        tokens.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_Rejects_User_Without_University()
    {
        var user = CreateUser(); user.UniversityId = Guid.Empty;
        var users = new Mock<IAuthenticationRepository<AppUser>>();
        var tokens = new Mock<IRefreshTokenRepository>();
        var jwt = new Mock<IJwtService>();
        users.Setup(r => r.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>())).ReturnsAsync(new[] { user });
        Assert.Null(await CreateService(users, tokens, jwt).LoginAsync(new LoginRequest(user.Email, Password)));
        tokens.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Staff)]
    public async Task Current_Role_Is_Issued_On_Login_And_Refresh(UserRole role)
    {
        var user = CreateUser(); user.Role = role;
        var users = new Mock<IAuthenticationRepository<AppUser>>();
        var tokens = new Mock<IRefreshTokenRepository>();
        var jwt = new Mock<IJwtService>();
        users.Setup(r => r.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>())).ReturnsAsync(new[] { user });
        users.Setup(r => r.GetByIdAsync(user.UserId)).ReturnsAsync(user);
        var stored = new List<RefreshToken>();
        tokens.Setup(r => r.AddAsync(It.IsAny<RefreshToken>())).Callback<RefreshToken>(stored.Add).Returns(Task.CompletedTask);
        tokens.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync((Expression<Func<RefreshToken, bool>> filter) => stored.Where(filter.Compile()).ToList());
        jwt.Setup(r => r.GenerateRefreshToken()).Returns(() => Guid.NewGuid().ToString());
        jwt.Setup(r => r.GenerateAccessToken(user.UserId, user.FullName, user.Email, role.ToString(), user.UniversityId, user.SecurityVersion, user.MustChangePassword, It.IsAny<Guid?>())).Returns("access");
        var service = CreateService(users, tokens, jwt);
        var login = await service.LoginAsync(new LoginRequest(user.Email, Password));
        Assert.NotNull(login); Assert.Equal(role.ToString(), login.Role);
        user.Role = UserRole.Student;
        var refresh = await service.RefreshTokenAsync(new RefreshTokenRequest(login.RefreshToken));
        Assert.NotNull(refresh); Assert.Equal("Student", refresh.Role);
        jwt.Verify(r => r.GenerateAccessToken(user.UserId, user.FullName, user.Email, "Student", user.UniversityId, user.SecurityVersion, user.MustChangePassword, user.ActiveSessionId), Times.Once);
    }
}
