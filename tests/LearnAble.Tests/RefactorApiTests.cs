using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class RefactorApiTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;

    public RefactorApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<AppUser> CreateUserAsync(UserRole role)
    {
        await using var context = new LearnAbleDbContext(_factory.DatabaseOptions);
        var universityId = (await context.AppUsers.FirstAsync(user => user.Role == UserRole.Lecturer)).UniversityId;
        var user = new AppUser
        {
            UniversityId = universityId,
            Role = role,
            Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..15],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        context.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser user, object? body = null)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests",
            Audience = "AudioTests",
            AccessTokenExpiryMinutes = 60
        }));
        var token = jwt.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, false);
        var request = new HttpRequestMessage(method, "/api/v1/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return _client.SendAsync(request);
    }

    [Theory]
    [InlineData("questions")]
    [InlineData("questionoptions")]
    public async Task Student_Cannot_Read_Answer_Bank_List_Or_Detail(string resource)
    {
        var student = await CreateUserAsync(UserRole.Student);
        await using var context = new LearnAbleDbContext(_factory.DatabaseOptions);
        var id = resource == "questions" ? (await context.Questions.FirstAsync()).QuestionId : (await context.QuestionOptions.FirstAsync()).OptionId;
        foreach (var path in new[] { resource, $"{resource}/{id}" })
        {
            var response = await SendAsync(HttpMethod.Get, path, student);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.DoesNotContain("isCorrect", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Editing_An_Active_Question_Requires_Reactivation()
    {
        var lecturer = await CreateUserAsync(UserRole.Lecturer);
        await using var context = new LearnAbleDbContext(_factory.DatabaseOptions);
        var topic = await context.Topics.FirstAsync();
        var question = new Question
        {
            CreatedBy = lecturer.UserId,
            CreatorRole = UserRole.Lecturer,
            TopicId = topic.TopicId,
            QuestionType = QuestionType.Essay,
            Content = "Original",
            Status = QuestionStatus.Active
,ExamTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId        };
        context.Add(question);
        await context.SaveChangesAsync();
        var response = await SendAsync(HttpMethod.Put, $"questions/{question.QuestionId}", lecturer,
            new { content = "Changed", questionType = "Essay", difficulty = "Medium", defaultScore = 1 ,examTypeId=LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId});
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await context.Entry(question).ReloadAsync();
        Assert.Equal(QuestionStatus.Draft, question.Status);
        var activation = await SendAsync(HttpMethod.Patch, $"questions/{question.QuestionId}/activate", lecturer);
        Assert.Equal(HttpStatusCode.Conflict, activation.StatusCode); // Audio is required before approval.
    }
}
