using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CurrentUserApiTests
{
    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Staff)]
    [InlineData(UserRole.Examiner)]
    [InlineData(UserRole.Lecturer)]
    [InlineData(UserRole.Student)]
    public async Task ReturnsCurrentDatabaseProfileAndOwnUniversityForEveryRole(UserRole role)
    {
        using var factory = new AudioApiFactory();
        using var client = factory.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var university = await db.Universities.FirstAsync(item => item.Status == UniversityStatus.Active);
        var user = new AppUser { UniversityId = university.UniversityId, Role = role, FullName = "Original name",
            Email = Guid.NewGuid().ToString("N") + "@example.invalid", UserCode = Guid.NewGuid().ToString("N")[..15] };
        db.Add(user); await db.SaveChangesAsync();
        var token = StaffManagementApiTests.Token(user);
        user.FullName = "Updated profile name";
        user.Email = Guid.NewGuid().ToString("N") + "@example.invalid";
        user.Phone = "0901234567"; user.DateOfBirth = new DateOnly(2001, 2, 3); user.Gender = "Other";
        university.Name = "Current university name"; university.ShortName = "CU"; university.LogoUrl = "https://images.example.invalid/university.png";
        var linked = role == UserRole.Student;
        var other = await db.AppUsers.FirstAsync(item => item.UserId != user.UserId);
        db.Add(new GoogleAccountLink { UserId = linked ? user.UserId : other.UserId, Subject = "private-google-subject" });
        await db.SaveChangesAsync();

        using var request = Me(token, $"?userId={other.UserId}&universityId={Guid.NewGuid()}");
        var response = await client.SendAsync(request);
        var data = await Data(response);
        Assert.Equal(user.UserId, data.GetProperty("userId").GetGuid());
        Assert.Equal(university.UniversityId, data.GetProperty("universityId").GetGuid());
        Assert.Equal(user.UserCode, data.GetProperty("userCode").GetString());
        Assert.Equal(user.FullName, data.GetProperty("fullName").GetString());
        Assert.Equal(user.Email, data.GetProperty("email").GetString());
        Assert.Equal(role.ToString(), data.GetProperty("role").GetString());
        Assert.Equal("Active", data.GetProperty("status").GetString());
        Assert.Equal("0901234567", data.GetProperty("phone").GetString());
        Assert.Equal("2001-02-03", data.GetProperty("dateOfBirth").GetString());
        Assert.Equal("Other", data.GetProperty("gender").GetString());
        Assert.False(data.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(linked, data.GetProperty("googleLinked").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("photo").ValueKind);
        var school = data.GetProperty("university");
        Assert.Equal(university.Code, school.GetProperty("code").GetString());
        Assert.Equal(university.Name, school.GetProperty("name").GetString());
        Assert.Equal(university.ShortName, school.GetProperty("shortName").GetString());
        Assert.Equal(university.LogoUrl, school.GetProperty("logoUrl").GetString());
        Assert.True(response.Headers.CacheControl!.NoStore);
        var json = await response.Content.ReadAsStringAsync();
        foreach (var secret in new[] { "passwordHash", "accessToken", "refreshToken", "securityVersion", "private-google-subject", "objectKey", "bucket" })
        { Assert.DoesNotContain(secret, json, StringComparison.OrdinalIgnoreCase); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StudentPhotoIsSignedOnlyForOwnUniversityAndDisappearsWhenRemoved(bool foreignUniversity)
    {
        using var factory = new AudioApiFactory();
        var storage = new PhotoStorage();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IStudentPhotoStorage>(); services.AddSingleton<IStudentPhotoStorage>(storage);
        }));
        using var client = app.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var student = await db.StudentProfiles.Include(item => item.AppUser).FirstAsync(item => item.AppUser.Status == UserStatus.Active);
        var owner = student.AppUser;
        var uploadUniversity = foreignUniversity
            ? await db.Universities.Where(item => item.UniversityId != owner.UniversityId).Select(item => item.UniversityId).FirstAsync()
            : owner.UniversityId;
        var upload = new AccountImportPhoto { UniversityId = uploadUniversity, Bucket = "private-photo-bucket", ObjectKey = "private-object-key",
            Status = "Attached", ContentType = "image/png", ContentSha256 = new string('a', 64), SizeBytes = 128, ExpiresAt = DateTimeOffset.UtcNow.AddHours(1) };
        var photo = new StudentPhoto { StudentId = owner.UserId, UploadId = upload.PhotoId, UploadedBy = owner.UserId };
        db.AddRange(upload, photo); await db.SaveChangesAsync();
        var token = StaffManagementApiTests.Token(owner);
        using var request = Me(token);
        var before = DateTimeOffset.UtcNow;
        var data = await Data(await client.SendAsync(request));
        var view = data.GetProperty("photo");
        if (foreignUniversity)
        {
            Assert.Equal(JsonValueKind.Null, view.ValueKind);
            Assert.Null(storage.Key);
            return;
        }
        Assert.Equal("https://photos.example.invalid/view?signature=test", view.GetProperty("url").GetString());
        Assert.Equal(photo.Revision, view.GetProperty("revision").GetGuid());
        Assert.InRange(view.GetProperty("expiresAt").GetDateTimeOffset(), before.AddMinutes(5), DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal(upload.Bucket, storage.Bucket);
        Assert.Equal(upload.ObjectKey, storage.Key);
        Assert.DoesNotContain("private-photo-bucket", data.GetRawText()); Assert.DoesNotContain("private-object-key", data.GetRawText());
        db.Remove(photo); await db.SaveChangesAsync();
        using var reload = Me(token);
        Assert.Equal(JsonValueKind.Null, (await Data(await client.SendAsync(reload))).GetProperty("photo").ValueKind);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("revoked")]
    [InlineData("deleted")]
    public async Task InvalidCurrentAccountCannotReadProfile(string change)
    {
        using var factory = new AudioApiFactory();
        using var client = factory.CreateClient();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var user = new AppUser { UniversityId = await db.Universities.Select(item => item.UniversityId).FirstAsync(), Role = UserRole.Staff,
            FullName = "Session test", Email = Guid.NewGuid().ToString("N") + "@example.invalid", UserCode = Guid.NewGuid().ToString("N")[..15] };
        db.Add(user); await db.SaveChangesAsync();
        var token = StaffManagementApiTests.Token(user);
        if (change == "inactive") { user.Status = UserStatus.Inactive; }
        if (change == "revoked") { user.SecurityVersion++; }
        if (change == "deleted") { db.Remove(user); }
        await db.SaveChangesAsync();
        using var request = Me(token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task AnonymousCannotReadProfile()
    {
        using var factory = new AudioApiFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    private static HttpRequestMessage Me(string token, string query = "")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me" + query);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); return request;
    }
    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private sealed class PhotoStorage : IStudentPhotoStorage
    {
        public string? Bucket { get; private set; }
        public string? Key { get; private set; }
        public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expires, CancellationToken ct)
        { Bucket = bucket; Key = key; return Task.FromResult("https://photos.example.invalid/view?signature=test"); }
        public Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(string bucket, string key, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct) => throw new NotSupportedException();
    }
}
