using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AudioApiFactory : WebApplicationFactory<Program>
{
    // Share EF's internal provider while each factory retains its unique database name.
    // A separate root per fixture exhausts EF's provider warning threshold as the suite grows.
    private static readonly InMemoryDatabaseRoot DatabaseRoot = new();
    public AudioApiFactory() { }
    internal AudioApiFactory(DbContextOptions<LearnAbleDbContext> options) { DatabaseOptions = options; }
    public const string Secret = "audio-integration-tests-only-secret-000000000000000000000000000000";
    public DbContextOptions<LearnAbleDbContext> DatabaseOptions { get; } = new DbContextOptionsBuilder<LearnAbleDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString(), DatabaseRoot).Options;
    public FakeAudioStorage Storage { get; } = new();
    public FakeMaterialStorage MaterialStorage { get; } = new();

    private FakeExamStorage? _examStorage;
    public FakeExamStorage ExamStorage => _examStorage ??= new(Storage);
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Program validates DB settings before our test DbContext is registered.
        // These process-local placeholders never connect to PostgreSQL: the factory
        // injects DatabaseOptions below, including for optional PostgreSQL tests.
        Environment.SetEnvironmentVariable("DB_HOST", "127.0.0.1");
        Environment.SetEnvironmentVariable("DB_PORT", "1");
        Environment.SetEnvironmentVariable("DB_NAME", "learnable_api_tests");
        Environment.SetEnvironmentVariable("DB_USER", "test_only");
        Environment.SetEnvironmentVariable("DB_PASSWORD", "unused");
        Environment.SetEnvironmentVariable("DB_SSL_MODE", "Disable");
        Environment.SetEnvironmentVariable("JWT_SECRET", Secret);
        Environment.SetEnvironmentVariable("JWT_ISSUER", "AudioTests");
        Environment.SetEnvironmentVariable("JWT_AUDIENCE", "AudioTests");
        Environment.SetEnvironmentVariable("JWT_ACCESS_TOKEN_EXPIRY_MINUTES", "60");
        Environment.SetEnvironmentVariable("JWT_REFRESH_TOKEN_EXPIRY_DAYS", "7");
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            // API tests inspect and retry queued credentials themselves. Never let
            // a local Email:Enabled setting start real delivery or race those assertions.
            foreach (var worker in services.Where(service => service.ImplementationType == typeof(CredentialEmailWorker) ||
                service.ImplementationType == typeof(ResultReleaseWorker) || service.ImplementationType == typeof(FaceEmbeddingWorker)).ToList())
            {
                services.Remove(worker);
            }
            services.RemoveAll<LearnAbleDbContext>();
            services.AddScoped(provider => new LearnAbleDbContext(DatabaseOptions, provider.GetRequiredService<IUniversityContext>()));
            // Components that build their own context (the TTS worker) must also use the test database.
            services.RemoveAll<DbContextOptions<LearnAbleDbContext>>();
            services.AddSingleton(DatabaseOptions);
            services.RemoveAll<IQuestionImageStorage>();
            services.AddSingleton<IQuestionImageStorage>(new FakeQuestionImageStorage(Storage));
            services.RemoveAll<IAudioObjectStorage>();
            services.AddSingleton<IAudioObjectStorage>(Storage);
            services.RemoveAll<LearnAble.BE.Repositories.Interfaces.IExamObjectStorage>();
            services.AddSingleton<LearnAble.BE.Repositories.Interfaces.IExamObjectStorage>(ExamStorage);
            services.RemoveAll<LearnAble.BE.Repositories.Interfaces.IMaterialObjectStorage>();
            services.AddSingleton<LearnAble.BE.Repositories.Interfaces.IMaterialObjectStorage>(MaterialStorage);
            using var db = new LearnAbleDbContext(DatabaseOptions);
            db.Database.EnsureCreated();
        });
    }
}

public sealed class FakeAudioStorage : IAudioObjectStorage
{
    public Dictionary<string, byte[]> Objects { get; } = new();
    public Dictionary<string, string> ContentTypes { get; } = new();
    public int Uploads { get; private set; }
    public int Deletes { get; private set; }
    public bool FailUpload { get; set; }
    public bool FailDelete { get; set; }
    public void ResetCalls() { Uploads = Deletes = 0; FailUpload = FailDelete = false; }
    public Task UploadAsync(string bucket, string key, Stream data, CancellationToken ct) => UploadAsync(bucket, key, data, "audio/mpeg", ct);
    public async Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct)
    {
        Uploads++;
        if (FailUpload) throw new FileStorageException();
        using var bytes = new MemoryStream(); await data.CopyToAsync(bytes, ct); Objects[key] = bytes.ToArray(); ContentTypes[key] = contentType;
    }
    public Task DeleteAsync(string bucket, string key, CancellationToken ct)
    {
        Deletes++;
        if (FailDelete) throw new FileStorageException();
        Objects.Remove(key); return Task.CompletedTask;
    }
    public Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct) => Task.FromResult(Objects.ContainsKey(key));
    public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct) =>
        Task.FromResult("https://storage.example/" + key + "?test-signature=example");
}

public class AudioApiTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;
    public AudioApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        factory.Storage.ResetCalls();
    }
    public static byte[] Mp3()
    {
        // One complete MPEG-1 Layer III frame, 128 kbps / 44.1 kHz.
        var bytes = new byte[417]; bytes[0] = 0xff; bytes[1] = 0xfb; bytes[2] = 0x90; bytes[3] = 0x64; return bytes;
    }
    private async Task<(Question Question, QuestionOption Option, AppUser User)> ParentAsync(UserRole role = UserRole.Lecturer, bool foreign = false)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var user = await db.AppUsers.FirstAsync(u => u.Role == role);
        var topic = await db.Topics.FirstAsync();
        if (foreign)
        {
            var university = await db.Universities.OrderBy(u => u.Code).FirstAsync(u => u.UniversityId != user.UniversityId);
            var subject = new Subject { UniversityId = university.UniversityId, SubjectCode = Guid.NewGuid().ToString("N")[..15] };
            topic = new Topic { SubjectId = subject.SubjectId };
            db.AddRange(subject, topic); await db.SaveChangesAsync();
        }
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var question = new Question { TopicId = topic.TopicId, CreatedBy = lecturer.UserId, QuestionType = QuestionType.Single, Content = "Audio test" ,ExamTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId};
        var option = new QuestionOption { QuestionId = question.QuestionId, Content = "A", DisplayOrder = 1 };
        db.AddRange(question, option); await db.SaveChangesAsync();
        return (question, option, user);
    }
    private static string Token(AppUser user) => new JwtService(Options.Create(new JwtSettings
    { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
        .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
    private Task<HttpResponseMessage> UploadAsync(string path, AppUser? user, byte[]? bytes = null, string fileName = "voice.mp3", HttpMethod? method = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes ?? Mp3()); file.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(file, "file", fileName);
        var request = new HttpRequestMessage(method ?? HttpMethod.Put, path) { Content = form };
        if (user is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user));
        return _client.SendAsync(request);
    }
    private Task<HttpResponseMessage> GetAsync(string path, AppUser user)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user)); return _client.SendAsync(request);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upload_Replace_And_Private_Playback_Work_For_Both_Parents(bool option)
    {
        var (question, choice, user) = await ParentAsync();
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(path, user)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        IStoredAudio first = option
            ? await db.QuestionOptionAudios.AsNoTracking().SingleAsync(a => a.OptionId == choice.OptionId)
            : await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        var oldKey = first.ObjectKey;
        Assert.StartsWith(option ? "audio/question-options/" : "audio/questions/", oldKey);
        Assert.Equal(Mp3(), _factory.Storage.Objects[oldKey]);
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(path, user, fileName: "replacement.mp3")).StatusCode);
        Assert.Equal(1, _factory.Storage.Deletes); Assert.False(_factory.Storage.Objects.ContainsKey(oldKey));
        var response = await GetAsync(path, user); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.StartsWith("https://storage.example/", body.GetProperty("url").GetString());
        Assert.Equal("replacement.mp3", body.GetProperty("audio").GetProperty("originalFileName").GetString());
        Assert.InRange(body.GetProperty("expiresAt").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(9), DateTimeOffset.UtcNow.AddMinutes(11));
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Anonymous_And_Student_Uploads_Are_Rejected_Before_Storage()
    {
        var (question, _, student) = await ParentAsync(UserRole.Student);
        var path = $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(path, student)).StatusCode);
        Assert.Equal(0, _factory.Storage.Uploads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Foreign_University_Parents_Return_404_Without_S3_Access(bool option)
    {
        var (question, choice, user) = await ParentAsync(foreign: true);
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(path, user)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(path, user)).StatusCode);
        Assert.Equal(0, _factory.Storage.Uploads);
    }

    [Theory]
    [InlineData("voice.txt", false)]
    [InlineData("voice.mp3", false)]
    [InlineData("voice.mp3", true)]
    public async Task Invalid_Content_Or_File_Extension_Is_Rejected(string name, bool empty)
    {
        var (question, _, user) = await ParentAsync();
        var response = await UploadAsync($"/api/v1/questions/{question.QuestionId}/audio", user, empty ? [] : "not MP3"u8.ToArray(), name);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal(0, _factory.Storage.Uploads);
    }

    [Fact]
    public async Task Oversized_File_Is_Rejected()
    {
        var (question, _, user) = await ParentAsync();
        var response = await UploadAsync($"/api/v1/questions/{question.QuestionId}/audio", user, new byte[(int)Mp3Upload.MaxBytes + 1]);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal(0, _factory.Storage.Uploads);
    }

    [Fact]
    public async Task S3_Failure_Does_Not_Replace_Metadata_Or_Delete_Current_File()
    {
        var (question, _, user) = await ParentAsync(); var path = $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var first = await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        _factory.Storage.FailUpload = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await UploadAsync(path, user, fileName: "failed-replacement.mp3")).StatusCode);
        var current = await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        Assert.Equal(first.ObjectKey, current.ObjectKey); Assert.Equal(0, _factory.Storage.Deletes);
    }

    [Fact]
    public async Task Cleanup_Failure_Does_Not_Report_A_Committed_Replacement_As_Failed()
    {
        var (question, _, user) = await ParentAsync(); var path = $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user)).StatusCode);
        _factory.Storage.FailDelete = true;
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(path, user, fileName: "new.mp3")).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal("new.mp3", (await db.QuestionAudios.SingleAsync(a => a.QuestionId == question.QuestionId)).OriginalFileName);
    }

    [Fact]
    public async Task Deleting_Option_Cleans_Up_Stored_Audio()
    {
        var (_, option, user) = await ParentAsync(); var path = $"/api/v1/questionoptions/{option.OptionId}/audio";
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user)).StatusCode);
        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/questionoptions/{option.OptionId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user));
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(request)).StatusCode); Assert.Equal(1, _factory.Storage.Deletes);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.QuestionOptionAudios.AnyAsync(a => a.OptionId == option.OptionId));
    }

    [Fact]
    public async Task Swagger_Describes_Multipart_Audio_Endpoints()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var schema = await response.Content.ReadFromJsonAsync<JsonElement>();
        var upload = schema.GetProperty("paths").EnumerateObject().Single(p => p.Name.Equals("/api/v1/questions/{id}/audio", StringComparison.OrdinalIgnoreCase)).Value.GetProperty("put");
        Assert.True(upload.GetProperty("requestBody").GetProperty("content").TryGetProperty("multipart/form-data", out _));
    }

    private Task<HttpResponseMessage> DeleteAsync(string path, AppUser? user)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, path);
        if (user is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user));
        return _client.SendAsync(request);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Put_Creates_Then_Replays_Without_New_S3_Objects_Or_Metadata_Changes(bool option)
    {
        var (question, choice, user) = await ParentAsync();
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        var first = await UploadAsync(path, user, method: HttpMethod.Put);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(path, first.Headers.Location!.AbsolutePath.ToLowerInvariant());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        IStoredAudio before = option
            ? await db.QuestionOptionAudios.AsNoTracking().SingleAsync(a => a.OptionId == choice.OptionId)
            : await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        Assert.Equal(64, before.ContentSha256!.Length);
        var replay = await UploadAsync(path, user, method: HttpMethod.Put);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        IStoredAudio after = option
            ? await db.QuestionOptionAudios.AsNoTracking().SingleAsync(a => a.OptionId == choice.OptionId)
            : await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        Assert.Equal(before.AudioId, after.AudioId); Assert.Equal(before.ObjectKey, after.ObjectKey);
        Assert.Equal(before.Revision, after.Revision); Assert.Equal(before.UploadedAt, after.UploadedAt);
        Assert.Equal(1, _factory.Storage.Uploads); Assert.Equal(0, _factory.Storage.Deletes);
        var changed = Mp3(); changed[^1] = 1;
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(path, user, changed, method: HttpMethod.Put)).StatusCode);
        Assert.Equal(2, _factory.Storage.Uploads); Assert.Equal(1, _factory.Storage.Deletes);
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(path, user, changed, method: HttpMethod.Put)).StatusCode);
        Assert.Equal(2, _factory.Storage.Uploads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_Removes_Only_Audio_And_Is_Idempotent(bool option)
    {
        var (question, choice, user) = await ParentAsync();
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user, method: HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DeleteAsync(path, user)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(path, user)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DeleteAsync(path, user)).StatusCode);
        Assert.Equal(1, _factory.Storage.Deletes);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.True(await db.Questions.AnyAsync(q => q.QuestionId == question.QuestionId));
        Assert.True(await db.QuestionOptions.AnyAsync(q => q.OptionId == choice.OptionId));
        Assert.False(await db.QuestionAudios.AnyAsync(a => a.QuestionId == question.QuestionId));
        Assert.False(await db.QuestionOptionAudios.AnyAsync(a => a.OptionId == choice.OptionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_S3_Delete_Retains_Metadata_And_Allows_Retry(bool option)
    {
        var (question, choice, user) = await ParentAsync();
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        await UploadAsync(path, user);
        _factory.Storage.FailDelete = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await DeleteAsync(path, user)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(path, user)).StatusCode);
        _factory.Storage.FailDelete = false;
        Assert.Equal(HttpStatusCode.OK, (await DeleteAsync(path, user)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(path, user)).StatusCode);
    }

    [Fact]
    public async Task Failed_Audio_Deletion_Does_Not_Delete_Parent_Option()
    {
        var (_, choice, user) = await ParentAsync();
        await UploadAsync($"/api/v1/questionoptions/{choice.OptionId}/audio", user);
        _factory.Storage.FailDelete = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await DeleteAsync($"/api/v1/questionoptions/{choice.OptionId}", user)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.True(await db.QuestionOptions.AnyAsync(o => o.OptionId == choice.OptionId));
        Assert.True(await db.QuestionOptionAudios.AnyAsync(a => a.OptionId == choice.OptionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Put_And_Delete_Respect_University_Scope(bool option)
    {
        var (question, choice, user) = await ParentAsync(foreign: true);
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(path, user, method: HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DeleteAsync(path, user)).StatusCode);
        Assert.Equal(0, _factory.Storage.Uploads); Assert.Equal(0, _factory.Storage.Deletes);
    }

    [Fact]
    public async Task Put_And_Delete_Reject_Anonymous_And_Student_Callers()
    {
        var (question, _, user) = await ParentAsync(UserRole.Student);
        var path = $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(path, null, method: HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await DeleteAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(path, user, method: HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(path, user)).StatusCode);
        Assert.Equal(0, _factory.Storage.Uploads); Assert.Equal(0, _factory.Storage.Deletes);
    }

    [Fact]
    public async Task Identical_Put_Repairs_A_Missing_S3_Object_Instead_Of_Trusting_Stale_Metadata()
    {
        var (question, _, user) = await ParentAsync();
        var path = $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user, method: HttpMethod.Put)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var previous = await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        _factory.Storage.Objects.Remove(previous.ObjectKey);
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(path, user, method: HttpMethod.Put)).StatusCode);
        var repaired = await db.QuestionAudios.AsNoTracking().SingleAsync(a => a.QuestionId == question.QuestionId);
        Assert.Equal(previous.AudioId, repaired.AudioId);
        Assert.NotEqual(previous.ObjectKey, repaired.ObjectKey);
        Assert.True(_factory.Storage.Objects.ContainsKey(repaired.ObjectKey));
        Assert.Equal(2, _factory.Storage.Uploads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Audio_Post_Is_Not_Allowed_And_Delete_Returns_The_Standard_Response(bool option)
    {
        var (question, choice, user) = await ParentAsync();
        var path = option ? $"/api/v1/questionoptions/{choice.OptionId}/audio" : $"/api/v1/questions/{question.QuestionId}/audio";
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await UploadAsync(path, user, method: HttpMethod.Post)).StatusCode);
        Assert.Equal(0, _factory.Storage.Uploads);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(path, user)).StatusCode);
        foreach (var attempt in new[] { 1, 2 })
        {
            var response = await DeleteAsync(path, user);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(json.GetProperty("success").GetBoolean());
            Assert.Equal("Audio deleted successfully", json.GetProperty("message").GetString());
            Assert.Equal(JsonValueKind.Null, json.GetProperty("data").ValueKind);
        }
        var swagger = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var operations = swagger.GetProperty("paths").EnumerateObject().Single(p => p.Name.Equals(path.Replace((option ? choice.OptionId : question.QuestionId).ToString(), "{id}"), StringComparison.OrdinalIgnoreCase)).Value;
        Assert.False(operations.TryGetProperty("post", out _));
        Assert.True(operations.TryGetProperty("put", out _));
        Assert.True(operations.GetProperty("delete").GetProperty("responses").TryGetProperty("200", out _));
    }
}
