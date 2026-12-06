using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class UserPhotoTests
{
    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Lecturer)]
    [InlineData(UserRole.Examiner)]
    [InlineData(UserRole.Staff)]
    public async Task StaffManagesPhotosForAllSupportedRolesWithOwnerOnlyReads(UserRole role)
    {
        using var factory = new AudioApiFactory();
        var storage = new Storage();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IUserPhotoStorage>(); services.AddSingleton<IUserPhotoStorage>(storage);
        }));
        using var client = app.CreateClient();
        AppUser staff, owner, outsider, foreign;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var universities = await db.Universities.Where(item => item.Status == UniversityStatus.Active).Select(item => item.UniversityId).Take(2).ToListAsync();
            AppUser User(UserRole type, Guid school) => new() { UniversityId = school, Role = type, FullName = "Photo account",
                UserCode = Guid.NewGuid().ToString("N")[..15], Email = Guid.NewGuid().ToString("N") + "@example.invalid" };
            staff = User(UserRole.Staff, universities[0]); owner = User(role, universities[0]);
            outsider = User(UserRole.Lecturer, universities[0]); foreign = User(UserRole.Staff, universities[1]);
            db.AddRange(staff, owner, outsider, foreign); await db.SaveChangesAsync();
        }
        async Task<HttpResponseMessage> Request(HttpMethod method, string path, AppUser actor, HttpContent? content = null)
        {
            using var request = new HttpRequestMessage(method, "/api/v1" + path) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", StaffManagementApiTests.Token(actor));
            return await client.SendAsync(request);
        }
        static MultipartFormDataContent Photo(Guid? revision = null)
        {
            var form = new MultipartFormDataContent(); form.Add(new ByteArrayContent(Png()), "File", "profile.png");
            if (revision.HasValue) { form.Add(new StringContent(revision.Value.ToString()), "ExpectedRevision"); }
            return form;
        }
        static async Task<JsonElement> Data(HttpResponseMessage response)
        {
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        }
        var path = $"/users/{owner.UserId}/photo";
        Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Put, path, foreign, Photo())).StatusCode);
        var uploaded = await Data(await Request(HttpMethod.Put, path, staff, Photo()));
        var revision = uploaded.GetProperty("revision").GetGuid();
        Assert.Equal(revision, (await Data(await Request(HttpMethod.Get, path, owner))).GetProperty("revision").GetGuid());
        Assert.Equal(revision, (await Data(await Request(HttpMethod.Get, "/auth/me", owner))).GetProperty("photo").GetProperty("revision").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Get, path, outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Get, path, foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Delete, path + "?expectedRevision=" + revision, foreign)).StatusCode);
        var legacy = await Request(HttpMethod.Get, $"/students/{owner.UserId}/photo", staff);
        Assert.Equal(role == UserRole.Student ? HttpStatusCode.OK : HttpStatusCode.NotFound, legacy.StatusCode);
        if (role != UserRole.Student)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Put, $"/students/{owner.UserId}/photo", staff, Photo(revision))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Delete, $"/students/{owner.UserId}/photo?expectedRevision={revision}", staff)).StatusCode);
        }
        if (role == UserRole.Staff)
        {
            // Staff may replace their own photo, as well as other supported users in their university.
            revision = (await Data(await Request(HttpMethod.Put, path, owner, Photo(revision)))).GetProperty("revision").GetGuid();
        }
        else
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Request(HttpMethod.Put, path, owner, Photo(revision))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Request(HttpMethod.Delete, path + "?expectedRevision=" + revision, owner)).StatusCode);
        }
        await using (var scope = app.Services.CreateAsyncScope())
        { await scope.ServiceProvider.GetRequiredService<IAccountImportProcessor>().PurgeAsync(default); }
        Assert.Single(storage.Objects); // Attached photos for every role must survive cleanup.
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Request(HttpMethod.Delete, path + "?expectedRevision=" + Guid.NewGuid(), staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Request(HttpMethod.Delete, path + "?expectedRevision=" + revision, staff)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(HttpMethod.Get, path, owner)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Data(await Request(HttpMethod.Get, "/auth/me", owner))).GetProperty("photo").ValueKind);
        await using (var scope = app.Services.CreateAsyncScope())
        { await scope.ServiceProvider.GetRequiredService<IAccountImportProcessor>().PurgeAsync(default); }
        Assert.Empty(storage.Objects);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.True(await verify.AuditLogs.AnyAsync(item => item.EntityId == owner.UserId && item.Action == "SetUserPhoto"));
        Assert.True(await verify.AuditLogs.AnyAsync(item => item.EntityId == owner.UserId && item.Action == "DeleteUserPhoto"));
    }
}
