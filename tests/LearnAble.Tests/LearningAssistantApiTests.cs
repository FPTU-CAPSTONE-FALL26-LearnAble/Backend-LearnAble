using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LearningAssistantApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private const string Base = "/api/v1/me/learning-assistant/conversations";
    private sealed class FakeModel : IAssistantModelClient
    {
        public Task<AssistantPublicTopic> ExtractPublicTopicAsync(string question, CancellationToken ct) =>
            Task.FromResult(new AssistantPublicTopic(null, 0, 0));

        public Task<AssistantEmbedding> EmbedAsync(string query, CancellationToken ct) => Task.FromResult(new AssistantEmbedding(new float[] { 1, 0 }, 3));
        public Task<AssistantGeneration> GenerateAsync(AssistantModelInput input, CancellationToken ct) => Task.FromResult(
            new AssistantGeneration(new[] { new AssistantPassage("course_material", "An explanation from the course.", input.Evidence.Select(e => e.Source.Id).ToList()) }, true, 10, 5));
    }
    private sealed class FakeRealtime : IAssistantRealtimeClient
    {
        public int Calls { get; private set; }
        public bool ClientManagedTurns { get; private set; }
        public Task<string> ConnectAsync(string sdp, string language, string safetyIdentifier, bool clientManagedTurns, CancellationToken ct)
        {
            Calls++;
            ClientManagedTurns = clientManagedTurns;
            return Task.FromResult("v=0\r\nm=audio 9 UDP/TLS/RTP/SAVPF 111\r\n");
        }
    }
    private WebApplicationFactory<Program> Host(IAssistantRealtimeClient? realtime = null, ILogger<LearningAssistantService>? logger = null) => factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
    {
        services.RemoveAll<IAssistantModelClient>();
        services.AddSingleton<IAssistantModelClient, FakeModel>();
        services.Configure<LearningAssistantSettings>(s => { s.Model = "fixture"; s.EmbeddingModel = "fixture"; s.EmbeddingDimensions = 2; });
        if (logger is not null)
        {
            services.AddSingleton(logger);
        }
        if (realtime is not null)
        {
            services.RemoveAll<IAssistantRealtimeClient>();
            services.AddSingleton(realtime);
            services.Configure<LearningAssistantSettings>(s =>
            {
                s.RealtimeEnabled = true;
                s.RealtimeModel = "fixture-realtime";
            });
        }
    }));
    private static string Token(AppUser user) => new JwtService(Options.Create(new JwtSettings
    {
        Secret = AudioApiFactory.Secret,
        Issuer = "AudioTests",
        Audience = "AudioTests",
        AccessTokenExpiryMinutes = 60
    })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, user.SecurityVersion, user.MustChangePassword);
    private static Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, AppUser? user, object? data = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (user is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user));
        if (data is not null) request.Content = JsonContent.Create(data);
        return client.SendAsync(request);
    }
    private async Task<(AppUser Student, Subject Subject)> Seed()
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var student = await db.StudentProfiles.Include(s => s.AppUser).FirstAsync();
        var subject = new Subject { UniversityId = student.AppUser.UniversityId!.Value, SubjectCode = Guid.NewGuid().ToString("N")[..20], SubjectNameEn = "Assistant test course" };
        var topic = new Topic { Subject = subject, SubjectId = subject.SubjectId, TopicName = "Patterns" };
        var material = new LearningMaterial
        {
            UniversityId = subject.UniversityId,
            Topic = topic,
            TopicId = topic.TopicId,
            Title = "Patterns",
            Status = MaterialStatus.Published,
            IndexingStatus = IndexingStatus.Completed,
            Revision = Guid.NewGuid(),
            UploadedBy = (await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer)).UserId
        };
        db.Add(new KnowledgeChunk
        {
            UniversityId = subject.UniversityId,
            SubjectId = subject.SubjectId,
            Material = material,
            MaterialId = material.MaterialId,
            DocumentVersion = material.Revision,
            Content = "A course-grounded explanation.",
            EmbeddingModel = "fixture",
            Embedding = new float[] { 1, 0 },
            IsPublished = true
        });
        db.Add(new CurriculumSubject { CurriculumId = student.CurriculumId, SubjectId = subject.SubjectId });
        await db.SaveChangesAsync();
        return (student.AppUser, subject);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Voice_headers_forward_only_a_single_valid_pair_to_retrieval(bool valid)
    {
        var logger = new Mock<ILogger<LearningAssistantService>>();
        using var host = Host(logger: logger.Object);
        using var client = host.CreateClient();
        var (student, subject) = await Seed();
        using var created = await Send(client, HttpMethod.Post, Base, student, new { courseId = subject.SubjectId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var conversationId = body.RootElement.GetProperty("data").GetProperty("conversationId").GetGuid();

        var sessionId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Base}/{conversationId}/messages");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(student));
        request.Headers.Add("X-Assistant-Voice-Session-Id", sessionId.ToString("D"));
        request.Headers.Add("X-Assistant-Voice-Turn-Id",
            valid ? new[] { turnId.ToString("D") } : new[] { turnId.ToString("D"), Guid.NewGuid().ToString("D") });
        request.Content = JsonContent.Create(new { message = "Explain patterns", searchMode = "course_only", stream = false });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entries = logger.Invocations.Where(invocation =>
            invocation.Method.Name == nameof(ILogger.Log) &&
            invocation.Arguments[2].ToString()!.StartsWith("Assistant voice retrieval", StringComparison.Ordinal));
        if (valid)
        {
            var state = Assert.IsAssignableFrom<IReadOnlyList<KeyValuePair<string, object?>>>(Assert.Single(entries).Arguments[2]);
            Assert.Contains(state, pair => pair.Key == "VoiceSessionId" && Equals(pair.Value, sessionId));
            Assert.Contains(state, pair => pair.Key == "VoiceTurnId" && Equals(pair.Value, turnId));

            using var retry = new HttpRequestMessage(HttpMethod.Post, request.RequestUri);
            retry.Headers.Authorization = request.Headers.Authorization;
            retry.Headers.Add("X-Assistant-Voice-Session-Id", sessionId.ToString("D"));
            retry.Headers.Add("X-Assistant-Voice-Turn-Id", turnId.ToString("D"));
            retry.Content = JsonContent.Create(new { message = "Explain patterns", searchMode = "course_only", stream = false });
            using var duplicate = await client.SendAsync(retry);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }
        else
        {
            Assert.Empty(entries);
        }
    }

    [Fact]
    public async Task Delete_all_requires_student_authentication_and_removes_history()
    {
        using var host = Host(); using var client = host.CreateClient();
        var (student, subject) = await Seed();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Delete, Base, null)).StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Delete, Base, lecturer)).StatusCode);
        var created = await Send(client, HttpMethod.Post, Base, student, new { courseId = subject.SubjectId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("conversationId").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Delete, Base, student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(client, HttpMethod.Get, $"{Base}/{id}/messages", student)).StatusCode);
        var listed = await Send(client, HttpMethod.Get, $"{Base}?courseId={subject.SubjectId}", student);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        Assert.Empty((await listed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray());
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Delete, Base, student)).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Realtime_signaling_enforces_identity_owner_and_current_course_access(bool clientManagedTurns)
    {
        var realtime = new FakeRealtime();
        using var host = Host(realtime);
        using var client = host.CreateClient();
        var (student, subject) = await Seed();
        var created = await Send(client, HttpMethod.Post, Base, student, new { courseId = subject.SubjectId });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("conversationId").GetGuid();
        var path = $"{Base}/{id}/realtime/sessions";
        const string sdp = "v=0\r\nm=audio 9 UDP/TLS/RTP/SAVPF 111\r\n";
        object offer = clientManagedTurns ? new { sdp, clientManagedTurns } : new { sdp };
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var other = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Student && u.UserId != student.UserId && u.UniversityId == student.UniversityId);
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, path, null, offer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Post, path, lecturer, offer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(client, HttpMethod.Post, path, other, offer)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, path, student, new { sdp = "invalid" })).StatusCode);
        Assert.Equal(0, realtime.Calls);
        var response = await Send(client, HttpMethod.Post, path, student, offer);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(id, data.GetProperty("conversationId").GetGuid());
        Assert.Equal("fixture-realtime", data.GetProperty("model").GetString());
        Assert.False(data.TryGetProperty("apiKey", out _));
        Assert.Equal(1, realtime.Calls);
        Assert.Equal(clientManagedTurns, realtime.ClientManagedTurns);
        db.RemoveRange(await db.CurriculumSubjects.Where(c => c.SubjectId == subject.SubjectId).ToListAsync());
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Post, path, student, offer)).StatusCode);
        Assert.Equal(1, realtime.Calls);
    }

    [Fact]
    public async Task Requires_student_authentication_and_curriculum_membership()
    {
        using var host = Host(); using var client = host.CreateClient();
        var (student, subject) = await Seed();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, Base, null, new { courseId = subject.SubjectId })).StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Post, Base, lecturer, new { courseId = subject.SubjectId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Post, Base, student, new { courseId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, Base, student, new { courseId = subject.SubjectId, language = "invalid" })).StatusCode);
    }

    [Fact]
    public async Task Conversation_message_sse_history_and_delete_preserve_contracts()
    {
        using var host = Host(); using var client = host.CreateClient();
        var (student, subject) = await Seed();
        var created = await Send(client, HttpMethod.Post, Base, student, new { courseId = subject.SubjectId, language = "en" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Contains("/messages", created.Headers.Location!.ToString());
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("conversationId").GetGuid();
        var response = await Send(client, HttpMethod.Post, $"{Base}/{id}/messages", student, new { message = "Explain", searchMode = "course_only" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal("supported", answer.GetProperty("evidenceStatus").GetString());
        Assert.Equal("course_material", answer.GetProperty("sources")[0].GetProperty("type").GetString());
        var audioPath = $"{Base}/{id}/messages/{answer.GetProperty("messageId").GetGuid()}/audio";
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, audioPath, null)).StatusCode);
        var audio = await Send(client, HttpMethod.Post, audioPath, student);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, audio.StatusCode);
        Assert.True(audio.Headers.CacheControl?.NoStore);
        var stream = await Send(client, HttpMethod.Post, $"{Base}/{id}/messages", student, new { message = "Simplify", searchMode = "course_only", stream = true });
        Assert.Equal("text/event-stream", stream.Content.Headers.ContentType!.MediaType);
        var events = await stream.Content.ReadAsStringAsync();
        Assert.Contains("event: sources", events); Assert.Contains("event: message.delta", events); Assert.Contains("event: message.completed", events);
        Assert.DoesNotContain("reasoning", events);
        var history = await Send(client, HttpMethod.Get, $"{Base}/{id}/messages", student);
        Assert.Equal(4, (await history.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Delete, $"{Base}/{id}", student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(client, HttpMethod.Get, $"{Base}/{id}/messages", student)).StatusCode);
    }

    [Fact]
    public async Task Course_revocation_and_owner_isolation_are_enforced_over_http()
    {
        using var host = Host(); using var client = host.CreateClient(); var (student, subject) = await Seed();
        var created = await Send(client, HttpMethod.Post, Base, student, new { courseId = subject.SubjectId });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("conversationId").GetGuid();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var other = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Student && u.UserId != student.UserId && u.UniversityId == student.UniversityId);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(client, HttpMethod.Get, $"{Base}/{id}/messages", other)).StatusCode);
        db.RemoveRange(await db.CurriculumSubjects.Where(c => c.SubjectId == subject.SubjectId).ToListAsync()); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Post, $"{Base}/{id}/messages", student, new { message = "Explain" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Get, $"{Base}?courseId={subject.SubjectId}", student)).StatusCode);
    }
}

