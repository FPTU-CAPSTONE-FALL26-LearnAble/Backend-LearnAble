using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class StudentPhotoTests
{
    internal sealed class Storage : IStudentPhotoStorage
    {
        public ConcurrentDictionary<string, byte[]> Objects { get; } = new();
        public bool FailDelete { get; set; }
        public async Task UploadAsync(string bucket, string key, Stream content, string type, CancellationToken ct)
        { using var data = new MemoryStream(); await content.CopyToAsync(data, ct); Objects[key] = data.ToArray(); }
        public Task DeleteAsync(string bucket, string key, CancellationToken ct)
        { if (FailDelete) { throw new LearnAble.BE.Repositories.Exceptions.FileStorageException(); } Objects.TryRemove(key, out _); return Task.CompletedTask; }
        public Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct) => Task.FromResult(Objects.ContainsKey(key));
        public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expires, CancellationToken ct) => Task.FromResult("https://photos.invalid/" + key);
    }
    internal static byte[] Png()
    {
        using var bitmap = new SkiaSharp.SKBitmap(2, 2);
        bitmap.Erase(SkiaSharp.SKColors.Blue);
        using var image = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return image.ToArray();
    }
    internal static byte[] Zip(params (string Name, byte[] Content)[] entries)
    {
        using var data = new MemoryStream();
        using (var archive = new ZipArchive(data, ZipArchiveMode.Create, true))
        {
            foreach (var entry in entries) { using var target = archive.CreateEntry(entry.Name).Open(); target.Write(entry.Content); }
        }
        return data.ToArray();
    }
    private static AccountImportInputRow Row(int row, string code) => new(row, new() { ["UserCode"] = code }, new());
    [Fact]
    public async Task ArchiveMatchesCodesCaseInsensitivelyAndReportsInvalidImages()
    {
        var rows = new[] { Row(2, "SE123"), Row(3, "SE124"), Row(4, "MISSING") };
        using var zip = new MemoryStream(Zip(("photos/se123.png", Png()), ("photos/SE124.jpg", new byte[] { 1, 2 })));
        var photos = await AccountImportPhotoArchive.ReadAsync(zip, "Student", rows, default);
        Assert.Single(photos);
        Assert.True(photos.ContainsKey(2));
        Assert.Single(rows[1].Errors);
        Assert.Empty(rows[2].Errors);
        Assert.Empty(await AccountImportPhotoArchive.ReadAsync(null, "Student", rows, default));
    }
    [Theory]
    [InlineData("../SE123.png", "INVALID_PHOTO_PATH")]
    [InlineData("OTHER.png", "UNMATCHED_PHOTO")]
    public async Task ArchiveRejectsInvalidPathsAndUnmatchedImages(string name, string code)
    {
        using var zip = new MemoryStream(Zip((name, Png())));
        var error = await Assert.ThrowsAsync<AccountImportException>(() => AccountImportPhotoArchive.ReadAsync(zip, "Student", [Row(2, "SE123")], default));
        Assert.Equal(code, error.Code);
    }
    [Fact]
    public async Task ArchiveRejectsDuplicateCodesAndNonStudentUploads()
    {
        using var zip = new MemoryStream(Zip(("SE123.png", Png()), ("se123.jpg", Png())));
        var duplicate = await Assert.ThrowsAsync<AccountImportException>(() => AccountImportPhotoArchive.ReadAsync(zip, "Student", [Row(2, "SE123")], default));
        Assert.Equal("DUPLICATE_PHOTO", duplicate.Code);
        zip.Position = 0;
        Assert.Equal("PHOTOS_STUDENT_ONLY", (await Assert.ThrowsAsync<AccountImportException>(() => AccountImportPhotoArchive.ReadAsync(zip, "Lecturer", [Row(2, "SE123")], default))).Code);
    }
    [Fact]
    public async Task OnlyStaffCanChangePhotosStudentsCanReadTheirOwnAndCleanupRetries()
    {
        using var factory = new AudioApiFactory();
        var storage = new Storage();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IStudentPhotoStorage>(); services.AddSingleton<IStudentPhotoStorage>(storage);
        }));
        using var client = app.CreateClient();
        AppUser staff, foreignStaff, student, anotherStudent;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            student = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Student && x.Status == UserStatus.Active);
            anotherStudent = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Student && x.UserId != student.UserId && x.UniversityId == student.UniversityId);
            staff = new AppUser { Role = UserRole.Staff, UniversityId = student.UniversityId, FullName = "Photo staff", UserCode = Guid.NewGuid().ToString("N"), Email = $"{Guid.NewGuid()}@example.invalid" };
            var foreign = new University { Code = Guid.NewGuid().ToString("N"), Name = "Other school" };
            db.Add(foreign);
            foreignStaff = new AppUser { Role = UserRole.Staff, UniversityId = foreign.UniversityId, FullName = "Other staff", UserCode = Guid.NewGuid().ToString("N"), Email = $"{Guid.NewGuid()}@example.invalid" };
            db.AddRange(staff, foreignStaff); await db.SaveChangesAsync();
        }
        async Task<HttpResponseMessage> Send(HttpMethod method, AppUser actor, HttpContent? body = null, string suffix = "")
        {
            var request = new HttpRequestMessage(method, $"/api/v1/students/{student.UserId}/photo{suffix}") { Content = body };
            var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId, actor.SecurityVersion, false));
            return await client.SendAsync(request);
        }
        static MultipartFormDataContent Form(Guid? revision = null)
        {
            var form = new MultipartFormDataContent(); form.Add(new ByteArrayContent(Png()), "file", "photo.png");
            if (revision.HasValue) { form.Add(new StringContent(revision.ToString()!), "expectedRevision"); }
            return form;
        }
        async Task<Guid> Revision(HttpResponseMessage response)
        {
            var responseText = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, responseText.Split("HEADERS", StringSplitOptions.None)[0]);
            var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("data").GetProperty("revision").GetGuid();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, student, Form())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, foreignStaff, Form())).StatusCode);
        var revision = await Revision(await Send(HttpMethod.Put, staff, Form()));
        Assert.Equal(revision, await Revision(await Send(HttpMethod.Get, student)));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, anotherStudent)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, student, suffix: "?expectedRevision=" + revision)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, staff, Form(Guid.NewGuid()))).StatusCode);
        var replacement = await Revision(await Send(HttpMethod.Put, staff, Form(revision)));
        Assert.NotEqual(revision, replacement);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, staff, suffix: "?expectedRevision=" + replacement)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, student)).StatusCode);
        await using var scope = app.Services.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<IAccountImportProcessor>();
        storage.FailDelete = true;
        await processor.PurgeAsync(default);
        await using (var pending = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.True(await pending.Set<AccountImportPhoto>().AnyAsync(x => x.Status == "DeletePending"));
        }
        storage.FailDelete = false;
        await processor.PurgeAsync(default);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.False(await verify.Set<AccountImportPhoto>().AnyAsync(x => x.Status == "DeletePending"));
        foreach (var abandoned in await verify.Set<AccountImportPhoto>().Where(x => x.Status == "Pending").ToListAsync())
        {
            abandoned.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        }
        await verify.SaveChangesAsync();
        await processor.PurgeAsync(default);
        Assert.Empty(storage.Objects);
    }
}
