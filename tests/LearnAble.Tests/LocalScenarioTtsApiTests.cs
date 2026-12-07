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

public sealed class LocalScenarioTtsApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    [Fact]
    public async Task ExistingEndpointsSupportScenarioJobsAndBodylessRetryWhileEnforcingAuthorization()
    {
        var storage = new LocalTtsTests.Storage();
        using var application = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILocalTtsStorage>(); services.AddSingleton<ILocalTtsStorage>(storage);
        }));
        using var client = application.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var student = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Student);
        var paper = new ExamPaper
        {
            Scenario = "Scenario API test",
            PaperCode = "SCENARIO-API",
            Name = "Scenario API",
            ExamSubject = new ExamSubject
            {
                CreatedBy = lecturer.UserId,
                SubjectId = await db.Subjects.Where(s => s.UniversityId == lecturer.UniversityId).Select(s => s.SubjectId).FirstAsync(),
                ExamTypeId = await db.ExamTypes.Where(t => t.UniversityId == lecturer.UniversityId).Select(t => t.ExamTypeId).FirstAsync(),
                SemesterId = await db.Semesters.Select(s => s.SemesterId).FirstAsync()
            }
        };
        db.Add(paper); await db.SaveChangesAsync();
        string Jwt(AppUser u) => new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
            .GenerateAccessToken(u.UserId, u.FullName, u.Email, u.Role.ToString(), u.UniversityId);
        async Task<HttpResponseMessage> Send(string path, object? body = null, string? token = null, string scheme = "Bearer", bool get = false)
        {
            using var request = new HttpRequestMessage(get ? HttpMethod.Get : HttpMethod.Post, "/api/v1" + path);
            if (token is not null) { request.Headers.Authorization = new AuthenticationHeaderValue(scheme, token); }
            if (body is not null) { request.Content = JsonContent.Create(body); }
            return await client.SendAsync(request);
        }
        static async Task<JsonElement> Data(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
        {
            using (response)
            {
                var json = await response.Content.ReadAsStringAsync();
                Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {json}");
                return JsonDocument.Parse(json).RootElement.GetProperty("data").Clone();
            }
        }
        var route = $"/exampapers/{paper.ExamPaperId}/scenario-audio";
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route + "/retry")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(route + "/retry", token: Jwt(student))).StatusCode);
        var queued = await Data(await Send(route + "/retry", token: Jwt(lecturer)), HttpStatusCode.Accepted);
        Assert.Equal("Pending", queued.GetProperty("status").GetString());
        Assert.Equal("LocalAgent", queued.GetProperty("processingMode").GetString());
        Assert.Equal("AGENT_OFFLINE", queued.GetProperty("waitingReason").GetString());
        var pair = await Data(await Send("/tts-agents/register", new
        {
            deviceName = "Scenario GPU",
            agentVersion = "1.0",
            modelVersion = "ngoc-huyen-kaggle-20261108",
            capabilities = LocalScenarioTtsTests.Capabilities
        }, Jwt(lecturer)));
        var token = pair.GetProperty("token").GetString();
        var claim = await Data(await Send("/tts-agents/jobs/claim", token: token, scheme: "TtsAgent"));
        Assert.Equal("ExamPaperScenario", claim.GetProperty("jobType").GetString());
        Assert.Equal(paper.ExamPaperId, claim.GetProperty("paperId").GetGuid());
        Assert.Equal(queued.GetProperty("jobId").GetGuid(), claim.GetProperty("jobId").GetGuid());
        var jobId = claim.GetProperty("jobId").GetGuid();
        var lease = new { leaseToken = claim.GetProperty("leaseToken").GetString() };
        await Data(await Send($"/tts-jobs/{jobId}/heartbeat", lease, token, "TtsAgent"));
        await Data(await Send($"/tts-jobs/{jobId}/upload-url", lease, token, "TtsAgent"));
        await Data(await Send($"/tts-jobs/{jobId}/complete", lease, token, "TtsAgent"));
        // Both storage fakes represent the same S3 bucket in this API fixture.
        foreach (var audio in storage.Final) { factory.Storage.Objects[audio.Key] = audio.Value; }
        var ready = await Data(await Send(route, token: Jwt(lecturer), get: true));
        Assert.Equal("Ready", ready.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Object, ready.GetProperty("audio").ValueKind);
        var swagger = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        Assert.True(swagger.GetProperty("paths").TryGetProperty("/api/v1/tts-agents/jobs/claim", out _));
    }
}
