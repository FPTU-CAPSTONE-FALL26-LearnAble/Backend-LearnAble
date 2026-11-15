using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Seed;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class FakeQuestionImageStorage(FakeAudioStorage storage) : IQuestionImageStorage
{
    public Task UploadAsync(string bucket, string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        lock (storage)
        {
            return storage.UploadAsync(bucket, key, content, contentType, cancellationToken);
        }
    }
    public Task DeleteAsync(string bucket, string key, CancellationToken cancellationToken)
    {
        lock (storage)
        {
            return storage.DeleteAsync(bucket, key, cancellationToken);
        }
    }
    public Task<bool> ExistsAsync(string bucket, string key, CancellationToken cancellationToken) => storage.ExistsAsync(bucket, key, cancellationToken);
    public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken cancellationToken) => storage.GetReadUrlAsync(bucket, key, expiresAt, cancellationToken);
}

public sealed partial class QuestionImageApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    internal readonly AudioApiFactory Factory;
    private readonly HttpClient _client;
    internal sealed record Scenario(AppUser Owner, Guid QuestionId, Guid TopicId);

    public QuestionImageApiTests(AudioApiFactory factory)
    {
        Factory = factory;
        _client = factory.CreateClient();
    }

    public static byte[] ImageBytes(SKEncodedImageFormat format = SKEncodedImageFormat.Png, int width = 12, int height = 8)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.RoyalBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, 90);
        return encoded.ToArray();
    }

    internal async Task<Scenario> Setup()
    {
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        var owner = await db.AppUsers.FirstAsync(user => user.Role == UserRole.Lecturer && user.Status == UserStatus.Active);
        var topic = await db.Topics.FirstAsync(topic => topic.Subject.UniversityId == owner.UniversityId && topic.IsActive && topic.Subject.IsActive);
        var question = await Data(await Send(owner, HttpMethod.Post, "/questions", new
        {
            topicId = topic.TopicId,
            examTypeId = ExamTypeSeedData.DevelopmentFinalId,
            content = "Question with a diagram",
            questionType = "Essay",
            maxWords = 200
        }), HttpStatusCode.Created);
        return new(owner, question.GetProperty("questionId").GetGuid(), topic.TopicId);
    }

    private static string Token(AppUser actor) => new JwtService(Options.Create(new JwtSettings
    {
        Secret = AudioApiFactory.Secret,
        Issuer = "AudioTests",
        Audience = "AudioTests",
        AccessTokenExpiryMinutes = 60
    })).GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId);

    internal Task<HttpResponseMessage> Send(AppUser? actor, HttpMethod method, string path, object? body = null, string? tag = null)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (actor is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(actor));
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        if (tag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", tag);
        }
        return _client.SendAsync(request);
    }

    internal static async Task<JsonElement> Data(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, received {response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("data").Clone();
    }

    internal Task<HttpResponseMessage> Get(Scenario scenario) => Send(scenario.Owner, HttpMethod.Get, $"/questions/{scenario.QuestionId}/images");

    internal Task<HttpResponseMessage> Upload(Scenario scenario, string? tag, string description = "A blue rectangle", byte[]? bytes = null, string fileName = "diagram.png", AppUser? actor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/questions/{scenario.QuestionId}/images");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(actor ?? scenario.Owner));
        if (tag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", tag);
        }
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes ?? ImageBytes()), "file", fileName);
        form.Add(new StringContent(description), "description");
        request.Content = form;
        return _client.SendAsync(request);
    }

    internal async Task<HttpResponseMessage> Add(Scenario scenario, string description = "A blue rectangle")
    {
        var state = await Get(scenario);
        await Data(state);
        var result = await Upload(scenario, state.Headers.ETag!.Tag, description);
        await Data(result, HttpStatusCode.Created);
        return result;
    }

    internal async Task ManualAudio(Scenario scenario)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/questions/{scenario.QuestionId}/audio");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(scenario.Owner));
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(AudioApiTests.Mp3());
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(content, "file", "question.mp3");
        request.Content = form;
        var response = await _client.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("png", SKEncodedImageFormat.Png, "image/png")]
    [InlineData("jpg", SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData("webp", SKEncodedImageFormat.Webp, "image/webp")]
    public async Task Real_Images_Are_Validated_Stored_And_Projected_With_Private_Urls(string extension, SKEncodedImageFormat format, string contentType)
    {
        var scenario = await Setup();
        var state = await Get(scenario);
        var result = await Upload(scenario, state.Headers.ETag!.Tag, bytes: ImageBytes(format), fileName: "diagram." + extension);
        var body = await Data(result, HttpStatusCode.Created);
        var image = Assert.Single(body.GetProperty("images").EnumerateArray());
        Assert.Equal(contentType, image.GetProperty("contentType").GetString());
        Assert.Equal(12, image.GetProperty("width").GetInt32());
        Assert.Equal(8, image.GetProperty("height").GetInt32());
        Assert.Equal("A blue rectangle", image.GetProperty("description").GetString());
        Assert.StartsWith("https://storage.example/", image.GetProperty("url").GetString());
        Assert.False(body.GetRawText().Contains("objectKey", StringComparison.OrdinalIgnoreCase));
        Assert.True(result.Headers.CacheControl!.NoStore);
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        var stored = await db.QuestionImages.SingleAsync(image => image.QuestionId == scenario.QuestionId);
        Assert.StartsWith("imgs/questions/", stored.ObjectKey);
        Assert.Equal(contentType, Factory.Storage.ContentTypes[stored.ObjectKey]);
        var generation = await db.QuestionAudioGenerations.SingleAsync(item => item.QuestionId == scenario.QuestionId && item.OptionId == null);
        Assert.Equal(AudioGenerationStatus.Pending, generation.Status);
        Assert.Equal(AudioGenerationText.Hash("Question with a diagram\n\nMô tả hình 1: A blue rectangle"), generation.ContentSha256);
        var source = await Data(await Send(scenario.Owner, HttpMethod.Get, $"/questions/{scenario.QuestionId}"));
        Assert.Equal(1, source.GetProperty("imageCount").GetInt32());
    }

    [Fact]
    public async Task Describe_Reorder_And_Delete_Update_Narration_And_Invalidate_Approval()
    {
        var scenario = await Setup();
        var first = await Add(scenario, "First image");
        var firstId = (await Data(first, HttpStatusCode.Created)).GetProperty("images")[0].GetProperty("imageId").GetGuid();
        var second = await Add(scenario, "Second image");
        var secondBody = await Data(second, HttpStatusCode.Created);
        var secondId = secondBody.GetProperty("images")[1].GetProperty("imageId").GetGuid();
        await ManualAudio(scenario);
        await Data(await Send(scenario.Owner, HttpMethod.Patch, $"/questions/{scenario.QuestionId}/activate"));
        var ordered = await Send(scenario.Owner, HttpMethod.Put, $"/questions/{scenario.QuestionId}/images/order",
            new { imageIds = new[] { secondId, firstId } }, second.Headers.ETag!.Tag);
        var body = await Data(ordered);
        Assert.Equal(secondId, body.GetProperty("images")[0].GetProperty("imageId").GetGuid());
        await using (var db = new LearnAbleDbContext(Factory.DatabaseOptions))
        {
            Assert.Equal(QuestionStatus.Draft, (await db.Questions.SingleAsync(item => item.QuestionId == scenario.QuestionId)).Status);
            var job = await db.QuestionAudioGenerations.SingleAsync(item => item.QuestionId == scenario.QuestionId && item.OptionId == null);
            Assert.Equal(AudioGenerationText.Hash("Question with a diagram\n\nMô tả hình 1: Second image\n\nMô tả hình 2: First image"), job.ContentSha256);
        }
        var described = await Send(scenario.Owner, HttpMethod.Patch, $"/questions/{scenario.QuestionId}/images/{secondId}",
            new { description = "Updated description" }, ordered.Headers.ETag!.Tag);
        await Data(described);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(scenario.Owner, HttpMethod.Patch, $"/questions/{scenario.QuestionId}/activate")).StatusCode);
        var deleted = await Send(scenario.Owner, HttpMethod.Delete, $"/questions/{scenario.QuestionId}/images/{secondId}", tag: described.Headers.ETag!.Tag);
        var remaining = await Data(deleted);
        Assert.Equal(firstId, Assert.Single(remaining.GetProperty("images").EnumerateArray()).GetProperty("imageId").GetGuid());
        Assert.Equal(1, remaining.GetProperty("images")[0].GetProperty("displayOrder").GetInt32());
        await ManualAudio(scenario);
        await Data(await Send(scenario.Owner, HttpMethod.Patch, $"/questions/{scenario.QuestionId}/activate"));
    }

    [Fact]
    public async Task Stale_Revisions_And_Invalid_Order_Cannot_Overwrite_New_Images()
    {
        var scenario = await Setup();
        var initial = await Get(scenario);
        var first = await Add(scenario);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Upload(scenario, initial.Headers.ETag!.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await Upload(scenario, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario.Owner, HttpMethod.Put, $"/questions/{scenario.QuestionId}/images/order",
            new { imageIds = new[] { Guid.NewGuid() } }, first.Headers.ETag!.Tag)).StatusCode);
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        Assert.Equal(1, await db.QuestionImages.CountAsync(image => image.QuestionId == scenario.QuestionId));
    }

    [Fact]
    public async Task File_Limits_And_Spoofed_Formats_Are_Rejected()
    {
        var scenario = await Setup();
        var state = await Get(scenario);
        var tag = state.Headers.ETag!.Tag;
        foreach (var bad in new[]
        {
            ("diagram.svg", System.Text.Encoding.UTF8.GetBytes("<svg/>")),
            ("diagram.png", new byte[] { 1, 2, 3 }),
            ("diagram.jpg", ImageBytes(SKEncodedImageFormat.Png))
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, bytes: bad.Item2, fileName: bad.Item1)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, bytes: ImageBytes(width: 8193, height: 1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, bytes: ImageBytes()[..40])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, description: " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, description: "Invalid\0description")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, description: new string('x', 2001))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(scenario, tag, bytes: new byte[5 * 1024 * 1024 + 1])).StatusCode);
        for (var index = 0; index < 5; index++)
        {
            await Add(scenario, "Image " + index);
        }
        var latest = await Get(scenario);
        Assert.Equal(HttpStatusCode.Conflict, (await Upload(scenario, latest.Headers.ETag!.Tag)).StatusCode);
    }

    [Fact]
    public async Task Ownership_And_Tenancy_Are_Checked_Before_Storage_Access()
    {
        var scenario = await Setup();
        var initial = await Get(scenario);
        var tag = initial.Headers.ETag!.Tag;
        var calls = Factory.Storage.Uploads;
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        foreach (var role in new[] { UserRole.Lecturer, UserRole.Examiner, UserRole.Student })
        {
            var actor = new AppUser { Role = role, UniversityId = scenario.Owner.UniversityId, UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
            db.Add(actor);
            await db.SaveChangesAsync();
            var expectedRead = role == UserRole.Student ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound;
            Assert.Equal(expectedRead, (await Send(actor, HttpMethod.Get, $"/questions/{scenario.QuestionId}/images")).StatusCode);
            var expectedWrite = role == UserRole.Lecturer ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
            Assert.Equal(expectedWrite, (await Upload(scenario, tag, actor: actor)).StatusCode);
        }
        var foreign = new AppUser
        {
            Role = UserRole.Lecturer,
            UniversityId = await db.Universities.Where(item => item.UniversityId != scenario.Owner.UniversityId).Select(item => item.UniversityId).FirstAsync(),
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        db.Add(foreign);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(scenario, tag, actor: foreign)).StatusCode);
        Assert.Equal(calls, Factory.Storage.Uploads);
    }

    [Fact]
    public async Task Storage_Failures_Do_Not_Create_Metadata_Or_Remove_Retryable_Metadata()
    {
        var scenario = await Setup();
        var state = await Get(scenario);
        Factory.Storage.FailUpload = true;
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Upload(scenario, state.Headers.ETag!.Tag)).StatusCode);
        }
        finally
        {
            Factory.Storage.FailUpload = false;
        }
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        Assert.False(await db.QuestionImages.AnyAsync(image => image.QuestionId == scenario.QuestionId));
        var created = await Add(scenario);
        var imageId = (await Data(created, HttpStatusCode.Created)).GetProperty("images")[0].GetProperty("imageId").GetGuid();
        Factory.Storage.FailDelete = true;
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Send(scenario.Owner, HttpMethod.Delete,
                $"/questions/{scenario.QuestionId}/images/{imageId}", tag: created.Headers.ETag!.Tag)).StatusCode);
        }
        finally
        {
            Factory.Storage.FailDelete = false;
        }
        Assert.True(await db.QuestionImages.AnyAsync(image => image.ImageId == imageId));
        await Data(await Send(scenario.Owner, HttpMethod.Delete, $"/questions/{scenario.QuestionId}/images/{imageId}", tag: created.Headers.ETag!.Tag));
    }

    [Fact]
    public async Task Editing_Question_Text_Keeps_Image_Descriptions_In_The_Tts_Input()
    {
        var scenario = await Setup();
        await Add(scenario, "The diagram description");
        await Data(await Send(scenario.Owner, HttpMethod.Put, $"/questions/{scenario.QuestionId}", new
        {
            examTypeId = ExamTypeSeedData.DevelopmentFinalId,
            content = "Updated question",
            questionType = "Essay",
            maxWords = 200
        }));
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        var generation = await db.QuestionAudioGenerations.SingleAsync(item => item.QuestionId == scenario.QuestionId && item.OptionId == null);
        Assert.Equal(AudioGenerationText.Hash("Updated question\n\nMô tả hình 1: The diagram description"), generation.ContentSha256);
    }

    [Fact]
    public async Task Transparent_Pixels_Are_Preserved_During_Normalization()
    {
        var scenario = await Setup();
        var state = await Get(scenario);
        using var bitmap = new SKBitmap(12, 8);
        bitmap.Erase(SKColors.Transparent);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        await Data(await Upload(scenario, state.Headers.ETag!.Tag, bytes: encoded.ToArray()), HttpStatusCode.Created);
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        var stored = await db.QuestionImages.SingleAsync(item => item.QuestionId == scenario.QuestionId);
        using var decoded = SKBitmap.Decode(Factory.Storage.Objects[stored.ObjectKey]);
        Assert.Equal(0, decoded.GetPixel(0, 0).Alpha);
    }

    [Fact]
    public async Task Activation_Rejects_A_Missing_Image_Even_When_Audio_Is_Current()
    {
        var scenario = await Setup();
        await Add(scenario);
        await ManualAudio(scenario);
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        var image = await db.QuestionImages.SingleAsync(image => image.QuestionId == scenario.QuestionId);
        Factory.Storage.Objects.Remove(image.ObjectKey);
        var result = await Send(scenario.Owner, HttpMethod.Patch, $"/questions/{scenario.QuestionId}/activate");
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        Assert.Contains("image", await result.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose() => _client.Dispose();
}
