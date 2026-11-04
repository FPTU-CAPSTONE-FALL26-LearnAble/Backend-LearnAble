using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ErdFieldCleanupApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task OpenApiOmitsRemovedFieldsAndKeepsSupportedOperations()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        var schemas = document.GetProperty("components").GetProperty("schemas");
        var removed = new[] { "totalCredits", "currentSemester", "audioHintText", "sourceType", "feedbackPolicy", "website", "primaryColor", "timezone" };
        foreach (var schema in schemas.EnumerateObject())
        {
            if (!schema.Value.TryGetProperty("properties", out var properties)) continue;
            foreach (var property in properties.EnumerateObject())
                Assert.DoesNotContain(property.Name, removed);
            if (schema.Name.Contains("Topic", StringComparison.Ordinal))
                Assert.False(properties.TryGetProperty("displayOrder", out _));
        }

        Assert.True(schemas.GetProperty("CreateQuestionRequestModel").GetProperty("properties").TryGetProperty("questionType", out _));
        Assert.True(schemas.GetProperty("QuestionOptionResponseModel").GetProperty("properties").TryGetProperty("displayOrder", out _));
        var paths = document.GetProperty("paths");
        Assert.False(paths.GetProperty("/api/v1/StudentProfiles/{id}").TryGetProperty("put", out _));
        Assert.True(paths.GetProperty("/api/v1/StudentProfiles/{id}/enrollment-status").TryGetProperty("patch", out _));
        Assert.True(paths.GetProperty("/api/v1/StudentProfiles/me/preferences").TryGetProperty("put", out _));
    }

    [Fact]
    public async Task LecturerCreatesDraftEssayWithoutRemovedFields()
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(user => user.Role == UserRole.Lecturer);
        var topic = await db.Topics.FirstAsync(item => item.Subject.UniversityId == lecturer.UniversityId);
        var type = await db.ExamTypes.FirstAsync(item => item.IsActive);
        using var request = Request(HttpMethod.Post, "/api/v1/Questions", lecturer, new
        {
            topicId = topic.TopicId,
            examTypeId = type.ExamTypeId,
            content = "Explain database atomicity.",
            questionType = "Essay",
            difficulty = "Medium",
            defaultScore = 2,
            referenceAnswer = "All writes succeed together or are rolled back.",
            gradingCriteria = "Correctly describes atomicity.",
            maxWords = 200
        });
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var data = result.GetProperty("data");
        Assert.False(data.TryGetProperty("audioHintText", out _));
        Assert.False(data.TryGetProperty("sourceType", out _));
        Assert.Equal("Essay", data.GetProperty("questionType").GetString());
        Assert.Equal("Draft", data.GetProperty("status").GetString());
        var saved = await db.Questions.SingleAsync(question => question.QuestionId == data.GetProperty("questionId").GetGuid());
        Assert.Equal(lecturer.UserId, saved.CreatedBy);
        Assert.Equal(200, saved.MaxWords);
        Assert.Equal("Correctly describes atomicity.", saved.GradingCriteria);
    }

    [Fact]
    public async Task RemovedSemesterUpdateRouteReturnsMethodNotAllowed()
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var admin = await db.AppUsers.FirstAsync(user => user.Role == UserRole.Admin);
        var student = await db.StudentProfiles.FirstAsync();
        using var request = Request(HttpMethod.Put, $"/api/v1/StudentProfiles/{student.UserId}", admin, new { currentSemester = 7 });
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private static HttpRequestMessage Request(HttpMethod method, string url, AppUser user, object body)
    {
        var tokens = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests",
            Audience = "AudioTests",
            AccessTokenExpiryMinutes = 60
        }));
        var token = tokens.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, user.IsSuperAdmin);
        var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}
