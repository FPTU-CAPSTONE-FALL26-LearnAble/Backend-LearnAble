using System.Linq.Expressions;
using System.IdentityModel.Tokens.Jwt;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public partial class AuthServiceTests
{
    [Fact]
    public async Task RealtimeAccessRejectsAReplacedSession()
    {
        var schedule = Guid.NewGuid();
        var university = Guid.NewGuid();
        var user = Guid.NewGuid();
        var currentSession = Guid.NewGuid();
        var repository = new Mock<IExamRoomRealtimeAccessRepository>();
        repository.Setup(x => x.GetAsync(schedule, university, user, default))
            .ReturnsAsync(new LearnAble.BE.Repositories.Queries.ExamRoomRealtimeAccessData(
                "Examiner", true, false, 0, true, currentSession));
        var access = new ExamRoomRealtimeAccess(repository.Object);
        var actor = new LearnAble.BE.Services.Interfaces.ExamRoomRealtimeActor(
            user, university, "Examiner", 0, DateTimeOffset.UtcNow.AddMinutes(5), Guid.NewGuid());
        Assert.False(await access.CanSubscribeAsync(schedule, actor, default));
        Assert.True(await access.CanSubscribeAsync(schedule, actor with { SessionId = currentSession }, default));
    }

    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Lecturer)]
    [InlineData(UserRole.Examiner)]
    [InlineData(UserRole.Staff)]
    [InlineData(UserRole.Admin)]
    public async Task LatestLoginReplacesSessionAndRefreshPreservesIt(UserRole role)
    {
        var user = CreateUser();
        user.Role = role;
        var users = new Mock<IAuthenticationRepository<AppUser>>();
        users.Setup(x => x.FindAsync(It.IsAny<Expression<Func<AppUser, bool>>>())).ReturnsAsync([user]);
        users.Setup(x => x.GetByIdAsync(user.UserId)).ReturnsAsync(user);
        var stored = new List<RefreshToken>();
        var tokens = new Mock<IRefreshTokenRepository>();
        tokens.Setup(x => x.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
            .ReturnsAsync((Expression<Func<RefreshToken, bool>> filter) => stored.Where(filter.Compile()).ToList());
        tokens.Setup(x => x.AddAsync(It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(stored.Add).Returns(Task.CompletedTask);
        var settings = Options.Create(new JwtSettings
        {
            Secret = new string('s', 64), Issuer = "test", Audience = "test", AccessTokenExpiryMinutes = 15
        });
        tokens.Setup(x => x.FindTokenUserIdAsync(It.IsAny<string>()))
            .ReturnsAsync((string token) => stored.SingleOrDefault(x => x.Token == token)?.UserId);
        tokens.Setup(x => x.GetForRotationAsync(It.IsAny<string>()))
            .ReturnsAsync((string token) => stored.SingleOrDefault(x => x.Token == token));
        var service = new AuthService(users.Object, tokens.Object, new JwtService(settings), settings);
        var validator = new UserSessionValidator(users.Object);
        var first = (await service.LoginAsync(new LoginRequest(user.Email, Password)))!;
        var firstSession = user.ActiveSessionId;
        var second = (await service.LoginAsync(new LoginRequest(user.Email, Password)))!;
        var currentSession = user.ActiveSessionId;
        Assert.NotEqual(firstSession, currentSession);
        Assert.Equal(currentSession.ToString(), new JwtSecurityTokenHandler().ReadJwtToken(second.AccessToken)
            .Claims.Single(x => x.Type == "session_id").Value);
        Assert.Null(await validator.ValidateAsync(user.UserId, user.UniversityId, role.ToString(), user.SecurityVersion, firstSession));
        Assert.NotNull(await validator.ValidateAsync(user.UserId, user.UniversityId, role.ToString(), user.SecurityVersion, currentSession));
        Assert.Null(await service.RefreshTokenAsync(new RefreshTokenRequest(first.RefreshToken)));
        var refreshed = await service.RefreshTokenAsync(new RefreshTokenRequest(second.RefreshToken));
        Assert.NotNull(refreshed);
        Assert.Equal(currentSession, user.ActiveSessionId);
        Assert.Null(await service.LoginAsync(new LoginRequest(user.Email, "wrong")));
        Assert.Equal(currentSession, user.ActiveSessionId);
        await service.LogoutAsync(new LogoutRequest(first.RefreshToken));
        Assert.Equal(currentSession, user.ActiveSessionId);
        await service.LogoutAsync(new LogoutRequest(refreshed.RefreshToken));
        Assert.Null(await validator.ValidateAsync(user.UserId, user.UniversityId, role.ToString(), user.SecurityVersion, currentSession));
        Assert.Null(await service.RefreshTokenAsync(new RefreshTokenRequest(refreshed.RefreshToken)));
    }
}
