using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LocalQuestionTtsApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    [Fact]
    public async Task GenerateAndAgentCompletionEnforceIdentityOwnershipAndTenantBoundaries()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILocalTtsStorage>();
            services.AddSingleton<ILocalTtsStorage>(new LocalTtsTests.Storage());
            services.PostConfigure<LocalTtsSettings>(settings => settings.QuestionVoices.Add(new()
            { Language = "en", VoiceId = "test-en", ModelId = "test-english-model", ModelVersion = "test-en-v1" }));
        }));
        using var client = host.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        await db.Database.EnsureCreatedAsync();
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var student = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Student && u.UniversityId == lecturer.UniversityId);
        var topic = await db.Topics.FirstAsync(t => t.Subject.UniversityId == lecturer.UniversityId);
        var other = new AppUser { UserId = Guid.NewGuid(), UniversityId = lecturer.UniversityId, Role = UserRole.Lecturer,
            Status = UserStatus.Active, FullName = "Other", Email = $"{Guid.NewGuid():N}@example.com", UserCode = Guid.NewGuid().ToString("N")[..12] };
        var foreign = new AppUser { UserId = Guid.NewGuid(), UniversityId = (await db.Universities.FirstAsync(u => u.UniversityId != lecturer.UniversityId)).UniversityId,
            Role = UserRole.Lecturer, Status = UserStatus.Active, FullName = "Foreign", Email = $"{Guid.NewGuid():N}@example.com", UserCode = Guid.NewGuid().ToString("N")[..12] };
        var question = new Question { TopicId = topic.TopicId, CreatedBy = lecturer.UserId, Content = "Read this question" };
        question.Options.Add(new QuestionOption { Content = "First answer", DisplayOrder = 1 });
        db.AddRange(other, foreign, question);
        await db.SaveChangesAsync();
        string Jwt(AppUser user) => new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
            .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        async Task<HttpResponseMessage> Send(string path, object? body = null, string? token = null, string scheme = "Bearer")
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1" + path);
            if (token is not null) { request.Headers.Authorization = new AuthenticationHeaderValue(scheme, token); }
            if (body is not null) { request.Content = JsonContent.Create(body); }
            return await client.SendAsync(request);
        }
        async Task<JsonElement> Data(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
        {
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == status, $"{response.StatusCode}: {text}");
            return JsonDocument.Parse(text).RootElement.GetProperty("data");
        }
        var route = $"/lecturer/questions/{question.QuestionId}/audio/generate";
        var body = new { idempotencyKey = Guid.NewGuid() };
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(route, body, Jwt(student))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(route, body, Jwt(other))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(route, body, Jwt(foreign))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(route, new { idempotencyKey = Guid.Empty }, Jwt(lecturer))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(route, new { idempotencyKey = Guid.NewGuid(), language = "en", voiceId = "unknown" }, Jwt(lecturer))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(route, new { idempotencyKey = Guid.NewGuid(), language = "fr" }, Jwt(lecturer))).StatusCode);
        var jobs = await Data(await Send(route, body, Jwt(lecturer)), HttpStatusCode.Accepted);
        Assert.Equal(2, jobs.GetArrayLength());
        var register = new { deviceName = "GPU", agentVersion = "0.1.0", modelVersion = "ngoc-huyen-kaggle-20261108" };
        var foreignDevice = await Data(await Send("/tts-agents/register", register, Jwt(foreign)));
        var foreignToken = foreignDevice.GetProperty("token").GetString()!;
        Assert.Equal(JsonValueKind.Null, (await Data(await Send("/tts-agents/jobs/claim", token: foreignToken, scheme: "TtsAgent"))).ValueKind);
        var device = await Data(await Send("/tts-agents/register", register, Jwt(lecturer)));
        var token = device.GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route, body, token, "TtsAgent")).StatusCode);
        for (var i = 0; i < 2; i++)
        {
            var claim = await Data(await Send("/tts-agents/jobs/claim", token: token, scheme: "TtsAgent"));
            Assert.Equal(question.QuestionId, claim.GetProperty("questionId").GetGuid());
            Assert.Equal("vi", claim.GetProperty("language").GetString());
            var jobId = claim.GetProperty("jobId").GetGuid();
            var lease = new { leaseToken = claim.GetProperty("leaseToken").GetString() };
            Assert.Equal(HttpStatusCode.NotFound, (await Send($"/tts-jobs/{jobId}/upload-url", lease, foreignToken, "TtsAgent")).StatusCode);
            await Data(await Send($"/tts-jobs/{jobId}/heartbeat", lease, token, "TtsAgent"));
            await Data(await Send($"/tts-jobs/{jobId}/upload-url", lease, token, "TtsAgent"));
            await Data(await Send($"/tts-jobs/{jobId}/complete", lease, token, "TtsAgent"));
        }
        db.ChangeTracker.Clear();
        Assert.Single(await db.QuestionAudios.Where(a => a.QuestionId == question.QuestionId).ToListAsync());
        Assert.Single(await db.QuestionOptionAudios.Where(a => a.QuestionOption.QuestionId == question.QuestionId).ToListAsync());
        var englishJobs = await Data(await Send(route, new { idempotencyKey = Guid.NewGuid(), language = "en", voiceId = "test-en", force = true }, Jwt(lecturer)), HttpStatusCode.Accepted);
        Assert.Equal(2, englishJobs.GetArrayLength());
        Assert.Equal(JsonValueKind.Null, (await Data(await Send("/tts-agents/jobs/claim", token: token, scheme: "TtsAgent"))).ValueKind);
        var englishDevice = await Data(await Send("/tts-agents/register", new { deviceName = "English GPU", agentVersion = "1", modelVersion = "test-en-v1" }, Jwt(lecturer)));
        var englishToken = englishDevice.GetProperty("token").GetString()!;
        var englishClaim = await Data(await Send("/tts-agents/jobs/claim", token: englishToken, scheme: "TtsAgent"));
        Assert.Equal("en", englishClaim.GetProperty("language").GetString());
        Assert.Equal("test-en", englishClaim.GetProperty("voiceId").GetString());
        Assert.Equal("test-english-model", englishClaim.GetProperty("modelId").GetString());
        Assert.Equal("test-en-v1", englishClaim.GetProperty("modelVersion").GetString());
    }
}
