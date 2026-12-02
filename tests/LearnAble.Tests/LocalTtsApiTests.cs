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

public sealed class LocalTtsApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    [Fact]
    public async Task PdfToPublishedAudioEnforcesSeparateDeviceCredentialsAndStudentVisibility()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILocalTtsStorage>();
            services.AddSingleton<ILocalTtsStorage>(new LocalTtsTests.Storage());
            // TTS and material publication must work without paid assistant provider credentials, as in CI.
            services.PostConfigure<LearningAssistantSettings>(settings => settings.ApiKey = "");
        }));
        using var client = host.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var student = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Student && u.UniversityId == lecturer.UniversityId);
        var topic = await db.Topics.FirstAsync(t => t.Subject.UniversityId == lecturer.UniversityId);
        string Jwt(AppUser u) => new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
            .GenerateAccessToken(u.UserId, u.FullName, u.Email, u.Role.ToString(), u.UniversityId);
        async Task<HttpResponseMessage> Send(string path, object? body = null, string? token = null, string scheme = "Bearer", HttpMethod? method = null)
        {
            var request = new HttpRequestMessage(method ?? HttpMethod.Post, "/api/v1" + path);
            if (token is not null) { request.Headers.Authorization = new AuthenticationHeaderValue(scheme, token); }
            if (body is HttpContent content) { request.Content = content; }
            else if (body is not null) { request.Content = JsonContent.Create(body); }
            return await client.SendAsync(request);
        }
        async Task<JsonElement> Data(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
        {
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == status, $"{response.StatusCode}: {text}");
            return JsonDocument.Parse(text).RootElement.GetProperty("data");
        }
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(LearningMaterialServiceTests.Pdf("TTS PDF page")), "file", "tts.pdf");
        form.Add(new StringContent(topic.TopicId.ToString()), "topicId"); form.Add(new StringContent("TTS PDF"), "title");
        var materialId = (await Data(await Send("/learningmaterials", form, Jwt(lecturer)), HttpStatusCode.Created)).GetProperty("materialId").GetGuid();
        var pages = await Data(await Send($"/lecturer/materials/{materialId}/slides", token: Jwt(lecturer), method: HttpMethod.Get));
        var pageId = pages[0].GetProperty("slideId").GetGuid();
        Assert.Equal("TTS PDF page", pages[0].GetProperty("originalText").GetString());
        var device = await Data(await Send("/tts-agents/register", new { deviceName = "GPU", agentVersion = "0.1.0", modelVersion = "ngoc-huyen-kaggle-20261108" }, Jwt(lecturer)));
        var deviceToken = device.GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/tts-agents/jobs/claim", token: Jwt(lecturer))).StatusCode);
        var body = new { voiceId = "learnable_vi", speed = 1, idempotencyKey = Guid.NewGuid() };
        var route = $"/lecturer/slides/{pageId}/audio/generate";
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(route, body, Jwt(student))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route, body, deviceToken, "TtsAgent")).StatusCode);
        var queued = await Data(await Send(route, body, Jwt(lecturer)), HttpStatusCode.Accepted);
        var again = await Data(await Send(route, body, Jwt(lecturer)), HttpStatusCode.Accepted);
        Assert.Equal(queued.GetProperty("jobId").GetGuid(), again.GetProperty("jobId").GetGuid());
        var claimed = await Data(await Send("/tts-agents/jobs/claim", token: deviceToken, scheme: "TtsAgent"));
        var jobId = claimed.GetProperty("jobId").GetGuid(); var lease = new { leaseToken = claimed.GetProperty("leaseToken").GetString() };
        var renewed = await Data(await Send($"/tts-jobs/{jobId}/heartbeat", lease, deviceToken, "TtsAgent"));
        Assert.True(renewed.GetProperty("leaseExpiresAt").GetDateTimeOffset() >= claimed.GetProperty("leaseExpiresAt").GetDateTimeOffset());
        await Data(await Send($"/tts-jobs/{jobId}/upload-url", lease, deviceToken, "TtsAgent"));
        await Data(await Send($"/tts-jobs/{jobId}/complete", lease, deviceToken, "TtsAgent"));
        await Data(await Send($"/tts-jobs/{jobId}/complete", lease, deviceToken, "TtsAgent"));
        var audioId = queued.GetProperty("audioId").GetGuid();
        await Data(await Send($"/lecturer/slides/{pageId}/audio/{audioId}/approve", token: Jwt(lecturer)));
        await Data(await Send($"/learningmaterials/{materialId}/publish", token: Jwt(lecturer), method: HttpMethod.Patch));
        var playback = await Data(await Send($"/student/slides/{pageId}/audio/playback-url", token: Jwt(student), method: HttpMethod.Get));
        Assert.Equal("Published", playback.GetProperty("availability").GetString());
        var studentPages = await Data(await Send($"/student/materials/{materialId}/slides", token: Jwt(student), method: HttpMethod.Get));
        Assert.False(studentPages[0].TryGetProperty("ttsText", out _));
        var other = await Data(await Send("/tts-agents/register", new { deviceName = "Second GPU", agentVersion = "0.2.0", modelVersion = "ngoc-huyen-kaggle-20261108" }, Jwt(lecturer)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/tts-agents/current", token: Jwt(lecturer), method: HttpMethod.Delete)).StatusCode);
        await Data(await Send("/tts-agents/current", token: deviceToken, scheme: "TtsAgent", method: HttpMethod.Delete));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/tts-agents/jobs/claim", token: deviceToken, scheme: "TtsAgent")).StatusCode);
        await Data(await Send("/tts-agents/heartbeat", new { modelVersion = "ngoc-huyen-kaggle-20261108", capabilities = "{}" }, other.GetProperty("token").GetString(), "TtsAgent"));
        await Data(await Send($"/lecturer/tts-agents/{other.GetProperty("agentId").GetGuid()}", token: Jwt(lecturer), method: HttpMethod.Delete));
        var swagger = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        Assert.True(swagger.GetProperty("paths").GetProperty("/api/v1/tts-agents/jobs/claim").GetProperty("post").GetProperty("security")[0].TryGetProperty("TtsAgent", out _));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/local-tts/index.html")).StatusCode);
    }
}
