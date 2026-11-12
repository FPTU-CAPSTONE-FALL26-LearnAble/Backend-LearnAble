using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Seed;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class QuestionOwnershipApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private async Task<HttpResponseMessage> Send(
        HttpMethod method,
        string route,
        AppUser user,
        object? body = null
    )
    {
        using var client = factory.CreateClient();
        var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        using var request = new HttpRequestMessage(method, "/api/v1/" + route);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task OtherLecturerAndExaminerCannotReadSourceOrAddOptionsEvenWithKnownIds()
    {
        using var initialize = factory.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var owner = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer && u.Status == UserStatus.Active);
        var topic = await db.Topics.FirstAsync(t => t.Subject.UniversityId == owner.UniversityId);
        var created = await Send(HttpMethod.Post, "questions", owner, new { topicId = topic.TopicId, examTypeId = ExamTypeSeedData.DevelopmentFinalId, content = "Private source", questionType = "Single", difficulty = "Easy" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("questionId").GetGuid();
        foreach (var role in new[]
        {
            UserRole.Lecturer,
            UserRole.Examiner
        }

        )
        {
            var stranger = new AppUser
            {
                UniversityId = owner.UniversityId,
                Role = role,
                Status = UserStatus.Active,
                UserCode = Guid.NewGuid().ToString("N")[..15],
                Email = $"{Guid.NewGuid():N}@example.com"};
            db.Add(stranger);
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"questions/{id}", stranger)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"questions/{id}/audio", stranger)).StatusCode);
            var list = await Send(HttpMethod.Get, $"questions?createdBy={owner.UserId}", stranger);
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            Assert.Equal(0, (await list.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("totalCount").GetInt32());
            if (role == UserRole.Lecturer)
            {
                Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "questionoptions", stranger, new { questionId = id, content = "Injected", isCorrect = true, displayOrder = 1 })).StatusCode);
            }
        }

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"questions/{id}", owner)).StatusCode);
        Assert.Empty(await db.QuestionOptions.Where(o => o.QuestionId == id).ToListAsync());
    }
}
