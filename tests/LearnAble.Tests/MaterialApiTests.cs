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
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using LearnAble.BE.Services.Materials;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.DTOs;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class MaterialApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private const string Base = "/api/v1/learningmaterials";
    private async Task<AppUser> User(UserRole role)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Role == role);
        if (user is not null) return user;
        user = new AppUser { Role = role, UniversityId = (await db.AppUsers.FirstAsync()).UniversityId,
            Email = $"{Guid.NewGuid():N}@example.com", UserCode = Guid.NewGuid().ToString("N")[..15], Status = UserStatus.Active };
        db.Add(user); await db.SaveChangesAsync(); return user;
    }
    private static string Token(AppUser user) => new JwtService(Options.Create(new JwtSettings
        { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
        .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
    private Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser? user, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        if (user is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user));
        return _client.SendAsync(request);
    }
    private static MultipartFormDataContent Form(string text, Guid? topic = null)
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(LearningMaterialServiceTests.Docx(text)), "file", "material.docx");
        if (topic.HasValue) { form.Add(new StringContent(topic.Value.ToString()), "topicId"); form.Add(new StringContent("Document title"), "title"); }
        return form;
    }
    private async Task<(Guid Id, AppUser Lecturer)> Create()
    {
        var lecturer = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var response = await Send(HttpMethod.Post, Base, lecturer, Form(Guid.NewGuid().ToString(), topic.TopicId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode); Assert.NotNull(response.Headers.Location);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (json.GetProperty("data").GetProperty("materialId").GetGuid(), lecturer);
    }

    [Fact]
    public async Task All_three_material_endpoints_support_pptx_image_ocr()
    {
        var ocr = new Mock<IImageOcr>();
        ocr.Setup(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync("Image evidence tiếng Việt");
        var model = new Mock<IAssistantModelClient>();
        model.Setup(x => x.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 1, 0 }, 1));
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IImageOcr>(); services.AddSingleton(ocr.Object);
            services.RemoveAll<IAssistantModelClient>(); services.AddSingleton(model.Object);
            services.PostConfigure<LearningAssistantSettings>(s => { s.ApiKey = "fixture-key"; s.EmbeddingDimensions = 2; });
        }));
        using var client = app.CreateClient();
        var lecturer = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var marker = Guid.NewGuid().ToString();
        MultipartFormDataContent Upload(bool create)
        {
            var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(PptxOcrTests.Presentation(marker + (create ? " first" : " replacement"))), "file", "scan.pptx");
            if (create) { form.Add(new StringContent(topic.TopicId.ToString()), "topicId"); form.Add(new StringContent("OCR presentation"), "title"); }
            return form;
        }
        async Task<HttpResponseMessage> Request(HttpMethod method, string path, HttpContent? content = null)
        {
            using var request = new HttpRequestMessage(method, path) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(lecturer));
            return await client.SendAsync(request);
        }
        using var created = await Request(HttpMethod.Post, Base, Upload(true));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var data = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        var id = data.GetProperty("materialId").GetGuid();
        Assert.Equal("Completed", data.GetProperty("indexingStatus").GetString());
        using var replaced = await Request(HttpMethod.Put, $"{Base}/{id}/file", Upload(false));
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        var material = await db.LearningMaterials.SingleAsync(x => x.MaterialId == id);
        Assert.Equal(OcrStatus.Done, material.OcrStatus);
        var slide = await db.Set<MaterialSlide>().SingleAsync(x => x.MaterialId == id && x.SourceHash == material.FileSha256 && x.PageNumber == 1);
        Assert.Contains("Image evidence tiếng Việt", slide.OriginalText);
        slide.TtsText = "Edited narration";
        slide.OriginalText = "Legacy text without OCR";
        material.OcrStatus = OcrStatus.NotRequired;
        await db.SaveChangesAsync();
        using var indexed = await Request(HttpMethod.Post, $"{Base}/{id}/index");
        Assert.Equal(HttpStatusCode.OK, indexed.StatusCode);
        await db.Entry(slide).ReloadAsync();
        Assert.Contains("Image evidence tiếng Việt", slide.OriginalText);
        Assert.Equal("Edited narration", slide.TtsText);
        ocr.Verify(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        Assert.Contains(await db.Set<KnowledgeChunk>().Where(x => x.MaterialId == id).ToListAsync(), c => c.Content.Contains("Image evidence tiếng Việt"));
    }

    [Fact]
    public async Task Lecturer_Can_Upload_And_Replace_Pptx()
    {
        var lecturer = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        MultipartFormDataContent Pptx(bool create)
        {
            var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(PptxUploadTests.Presentation(Guid.NewGuid().ToString())), "file", "lecture.pptx");
            if (create)
            {
                form.Add(new StringContent(topic.TopicId.ToString()), "topicId");
                form.Add(new StringContent("Presentation"), "title");
            }
            return form;
        }
        using var createForm = Pptx(true);
        var created = await Send(HttpMethod.Post, Base, lecturer, createForm);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var data = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal("PPTX", data.GetProperty("materialType").GetString());
        var id = data.GetProperty("materialId").GetGuid();
        using var replacement = Pptx(false);
        var replaced = await Send(HttpMethod.Put, $"{Base}/{id}/file", lecturer, replacement);
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        var stored = await db.LearningMaterials.SingleAsync(m => m.MaterialId == id);
        Assert.Equal(MaterialType.PPTX, stored.MaterialType);
        Assert.Equal("application/vnd.openxmlformats-officedocument.presentationml.presentation", stored.MimeType);
    }

    [Fact]
    public async Task Pptx_Slides_Can_Be_Repaired_Edited_And_Queued_Without_Losing_Narration_On_Replay()
    {
        var lecturer = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var firstText = Guid.NewGuid().ToString();
        var bytes = PptxUploadTests.Slides(firstText, "", "Third slide");
        MultipartFormDataContent Upload(bool create)
        {
            var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(bytes), "file", "slides.pptx");
            if (create)
            {
                form.Add(new StringContent(topic.TopicId.ToString()), "topicId");
                form.Add(new StringContent("Slides for audio"), "title");
            }
            return form;
        }
        using var createForm = Upload(true);
        var created = await Send(HttpMethod.Post, Base, lecturer, createForm);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("materialId").GetGuid();
        var path = $"/api/v1/lecturer/materials/{id}/slides";
        async Task<JsonElement[]> Pages()
        {
            var response = await Send(HttpMethod.Get, path, lecturer);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray().ToArray();
        }
        var pages = await Pages();
        Assert.Equal(3, pages.Length);
        Assert.Equal(new[] { 1, 2, 3 }, pages.Select(p => p.GetProperty("slideNumber").GetInt32()));
        Assert.All(pages, p => Assert.Equal("Slide", p.GetProperty("unitKind").GetString()));
        Assert.Equal(firstText, pages[0].GetProperty("ttsText").GetString()!.Trim());
        Assert.Equal("NEEDS_MANUAL_NARRATION", pages[1].GetProperty("extractionStatus").GetString());

        // Simulate a legacy PPTX stored before slide extraction was supported.
        db.RemoveRange(await db.Set<MaterialSlide>().Where(s => s.MaterialId == id).ToListAsync());
        var material = await db.LearningMaterials.SingleAsync(m => m.MaterialId == id);
        material.PageCount = null;
        var revision = material.Revision;
        await db.SaveChangesAsync();
        using var repairForm = Upload(false);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"{Base}/{id}/file", lecturer, repairForm)).StatusCode);
        pages = await Pages();
        Assert.Equal(3, pages.Length);
        var slideId = pages[0].GetProperty("slideId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Patch, $"/api/v1/lecturer/slides/{slideId}/tts-text", lecturer,
            JsonContent.Create(new { text = "Lecturer narration" }))).StatusCode);
        using var replayForm = Upload(false);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"{Base}/{id}/file", lecturer, replayForm)).StatusCode);
        var replay = await Pages();
        Assert.Equal(slideId, replay[0].GetProperty("slideId").GetGuid());
        Assert.Equal("Lecturer narration", replay[0].GetProperty("ttsText").GetString());
        await db.Entry(material).ReloadAsync();
        Assert.Equal(3, material.PageCount);
        // A same-file replay now retries KB indexing; its optimistic claim advances the material revision.
        // Slide identity and lecturer narration above remain tied to the unchanged source hash.
        Assert.NotEqual(revision, material.Revision);
        Assert.Equal(OcrStatus.NotRequired, material.OcrStatus);
        var generated = await Send(HttpMethod.Post, $"/api/v1/lecturer/materials/{id}/audio/generate", lecturer,
            JsonContent.Create(new { idempotencyKey = Guid.NewGuid(), voiceId = "learnable_vi", speed = 1 }));
        Assert.Equal(HttpStatusCode.Accepted, generated.StatusCode);
        var jobs = (await generated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("jobs");
        Assert.Equal(2, jobs.GetArrayLength());
    }

    [Fact]
    public async Task Index_endpoint_requires_lecturer_and_valid_tenant_visible_pdf()
    {
        var (id, lecturer) = await Create();
        var path = $"{Base}/{id}/index";
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Post, path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, path, await User(UserRole.Student))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"{Base}/{Guid.NewGuid()}/index", lecturer)).StatusCode);
        // This fixture is DOCX; fail before any provider request instead of pretending it was indexed.
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, path, lecturer)).StatusCode);
    }
    [Fact]
    public async Task Crud_And_Published_Reader_Access_Return_Standard_Responses()
    {
        var (id, lecturer) = await Create(); var student = await User(UserRole.Student); var examiner = await User(UserRole.Examiner);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"{Base}/{id}", student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"{Base}/{id}/file", examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"{Base}/{id}", lecturer, JsonContent.Create(new { title = "Renamed", description = "Updated" }))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Patch, $"{Base}/{id}/publish", lecturer)).StatusCode);
        var response = await Send(HttpMethod.Get, $"{Base}/{id}/file", student); Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"{Base}/{id}", examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"{Base}/{id}/file", lecturer, Form(Guid.NewGuid().ToString()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"{Base}/{id}/file", student)).StatusCode);
        var deleted = await Send(HttpMethod.Delete, $"{Base}/{id}", lecturer); Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal("Learning material deleted successfully", (await deleted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"{Base}/{id}", lecturer)).StatusCode);
    }
    [Theory]
    [InlineData(UserRole.Student)][InlineData(UserRole.Examiner)]
    public async Task Readers_Cannot_Upload_Replace_Update_Or_Delete(UserRole role)
    {
        var (id, _) = await Create(); var user = await User(role);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions); var topic = await db.Topics.FirstAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, Base, user, Form("reader upload", topic.TopicId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"{Base}/{id}/file", user, Form("reader replace"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"{Base}/{id}", user, JsonContent.Create(new { title = "Reader" }))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"{Base}/{id}", user)).StatusCode);
    }
    [Fact]
    public async Task Lecturer_Can_Create_And_Duplicates_Return_409()
    {
        var admin = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions); var topic = await db.Topics.FirstAsync(); var text = Guid.NewGuid().ToString();
        Assert.Equal(HttpStatusCode.Created, (await Send(HttpMethod.Post, Base, admin, Form(text, topic.TopicId))).StatusCode);
        var count = factory.MaterialStorage.Inner.Uploads;
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, Base, admin, Form(text, topic.TopicId))).StatusCode);
        Assert.Equal(count, factory.MaterialStorage.Inner.Uploads);
    }
    [Fact]
    public async Task Foreign_University_Material_And_Topic_Are_Not_Accessible()
    {
        var lecturer = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var foreign = await db.Universities.FirstAsync(u => u.UniversityId != lecturer.UniversityId);
        var subject = new Subject { UniversityId = foreign.UniversityId, SubjectCode = Guid.NewGuid().ToString("N")[..15] };
        var topic = new Topic { SubjectId = subject.SubjectId };
        var material = new LearningMaterial { UniversityId = foreign.UniversityId, TopicId = topic.TopicId, UploadedBy = lecturer.UserId };
        db.AddRange(subject, topic, material); await db.SaveChangesAsync();
        var count = factory.MaterialStorage.Inner.Uploads;
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, Base, lecturer, Form("foreign", topic.TopicId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"{Base}/{material.MaterialId}", lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"{Base}/{material.MaterialId}/file", lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"{Base}/{material.MaterialId}/file", lecturer, Form("foreign"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"{Base}/{material.MaterialId}", lecturer)).StatusCode);
        Assert.Equal(count, factory.MaterialStorage.Inner.Uploads);
    }
    [Fact]
    public async Task Invalid_File_And_Missing_File_Return_400_And_Anonymous_Returns_401()
    {
        var user = await User(UserRole.Lecturer);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions); var topic = await db.Topics.FirstAsync();
        var missing = new MultipartFormDataContent { { new StringContent(topic.TopicId.ToString()), "topicId" }, { new StringContent("Missing file"), "title" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, Base, user, missing)).StatusCode);
        var invalid = new MultipartFormDataContent { { new StringContent(topic.TopicId.ToString()), "topicId" }, { new StringContent("Invalid"), "title" }, { new ByteArrayContent("fake PDF"u8.ToArray()), "file", "fake.pdf" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, Base, user, invalid)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Post, Base, null, Form("anonymous", topic.TopicId))).StatusCode);
    }
    [Fact]
    public async Task S3_Failure_Returns_503_And_Leaves_Metadata()
    {
        var (id, lecturer) = await Create(); factory.MaterialStorage.Inner.FailDelete = true;
        try { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Send(HttpMethod.Delete, $"{Base}/{id}", lecturer)).StatusCode); }
        finally { factory.MaterialStorage.Inner.FailDelete = false; }
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"{Base}/{id}", lecturer)).StatusCode);
    }
}
