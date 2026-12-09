using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using LearnAble.BE.Repositories.Interfaces;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AdminStaffImportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdminCanImportStaffPhotosIntoSelectedUniversity(bool embedded)
    {
        using var app = new Harness();
        var admin = await app.Actor(UserRole.Admin); var other = await app.Actor(UserRole.Admin);
        var target = await app.Target(admin.UniversityId!.Value);
        var code = "SP" + Guid.NewGuid().ToString("N")[..12];
        var zip = embedded ? null : UserPhotoTests.Zip((code + "1.png", UserPhotoTests.Png()));
        var preview = await Data(await app.Preview(admin, target, Workbook(code, embedded: embedded), photoBytes: zip));
        Assert.Equal("Preview", preview.GetProperty("status").GetString());
        Assert.Equal("Ready", preview.GetProperty("rows")[0].GetProperty("photoStatus").GetString());
        Assert.Equal("Missing", preview.GetProperty("rows")[1].GetProperty("photoStatus").GetString());
        var id = preview.GetProperty("batchId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await app.Send(HttpMethod.Get, $"/{id}/rows/2/photo", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Send(HttpMethod.Get, $"/{id}/rows/2/photo", other)).StatusCode);
        await app.Send(HttpMethod.Post, $"/{id}/commit", admin, JsonContent.Create(new { operationId = Guid.NewGuid(), expectedRevision = preview.GetProperty("revision").GetGuid() }));
        await app.Process();
        var committed = await Data(await app.Send(HttpMethod.Get, $"/{id}", admin));
        Assert.Equal("Committed", committed.GetProperty("status").GetString());
        await using var db = app.Database();
        var photo = await db.Set<UserPhoto>().Include(p => p.Upload).Include(p => p.User).SingleAsync(p => p.User.UserCode == code + "1");
        Assert.Equal(UserRole.Staff, photo.User.Role); Assert.Equal(target, photo.User.UniversityId);
        Assert.Equal(target, photo.Upload.UniversityId); Assert.Equal("Attached", photo.Upload.Status);
        Assert.True(app.Photos.Objects.ContainsKey(photo.Upload.ObjectKey));
        Assert.False(await db.Set<UserPhoto>().AnyAsync(p => p.User.UserCode == code + "2"));
    }
    [Fact]
    public async Task AdminImportsIntoSelectedUniversityWithEmailedPasswordAndOwnedBatch()
    {
        using var app = new Harness();
        var admin = await app.Actor(UserRole.Admin);
        var otherAdmin = await app.Actor(UserRole.Admin);
        var target = await app.Target(admin.UniversityId!.Value);
        var template = await app.Send(HttpMethod.Get, $"/template?role=Staff&universityId={target}", admin);
        Assert.Equal(HttpStatusCode.OK, template.StatusCode);
        using var book = new XLWorkbook(new MemoryStream(await template.Content.ReadAsByteArrayAsync()));
        Assert.Equal(new[] { "UserCode", "FullName", "Email", "DateOfBirth", "Gender", "Phone", "Photo" },
            book.Worksheet("Staffs").Row(1).CellsUsed().Select(cell => cell.GetString()));
        var code = "AS" + Guid.NewGuid().ToString("N")[..12];
        var preview = await Data(await app.Preview(admin, target, Workbook(code)));
        Assert.Equal(target, preview.GetProperty("universityId").GetGuid());
        Assert.Equal("Preview", preview.GetProperty("status").GetString());
        var id = preview.GetProperty("batchId").GetGuid();
        var commit = new { operationId = Guid.NewGuid(), expectedRevision = preview.GetProperty("revision").GetGuid() };
        foreach (var path in new[] { $"/{id}", $"/{id}/result-file" })
        { Assert.Equal(HttpStatusCode.NotFound, (await app.Send(HttpMethod.Get, path, otherAdmin)).StatusCode); }
        Assert.Equal(HttpStatusCode.NotFound, (await app.Send(HttpMethod.Post, $"/{id}/commit", otherAdmin, JsonContent.Create(commit))).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await app.Send(HttpMethod.Post, $"/{id}/commit", admin, JsonContent.Create(commit))).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await app.Send(HttpMethod.Post, $"/{id}/commit", admin, JsonContent.Create(commit))).StatusCode);
        await app.Process();
        Assert.Equal("Committed", (await Data(await app.Send(HttpMethod.Get, $"/{id}", admin))).GetProperty("status").GetString());
        await using var db = app.Database();
        var users = await db.AppUsers.Where(user => user.UserCode.StartsWith(code)).ToListAsync();
        Assert.Equal(2, users.Count);
        foreach (var user in users)
        {
            Assert.Equal(UserRole.Staff, user.Role);
            Assert.Equal(target, user.UniversityId);
            Assert.False(user.MustChangePassword);
            Assert.False(await db.StudentProfiles.AnyAsync(profile => profile.UserId == user.UserId));
            Assert.False(await db.LecturerProfiles.AnyAsync(profile => profile.UserId == user.UserId));
            var email = await db.Set<CredentialEmail>().SingleAsync(item => item.UserId == user.UserId);
            Assert.Equal("Pending", email.Status);
            var protector = app.Services.GetRequiredService<IEmailPayloadProtector>();
            var password = JsonSerializer.Deserialize<CredentialEmailPayload>(protector.Unprotect(email.Id, email.EncryptedPayload!))!.Secret;
            Assert.Equal(8, password.Length);
            Assert.True(BCrypt.Net.BCrypt.Verify(password, user.PasswordHash));
            Assert.DoesNotContain(password, preview.GetRawText());
            var login = await app.Client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = user.Email, password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await app.Send(HttpMethod.Get, $"/{id}/result-file", admin)).StatusCode);
        Assert.Equal(2, await db.Set<CredentialEmail>().CountAsync(email => users.Select(user => user.UserId).Contains(email.UserId)));
    }

    [Fact]
    public async Task TargetUniversityAndRolePermissionsAreEnforcedAtTemplateAndPreview()
    {
        using var app = new Harness();
        var admin = await app.Actor(UserRole.Admin);
        var staff = await app.Actor(UserRole.Staff);
        var target = await app.Target(staff.UniversityId!.Value);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Send(HttpMethod.Get, "/template?role=Staff", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Send(HttpMethod.Get, $"/template?role=Staff&universityId={Guid.Empty}", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Preview(admin, null, Workbook("MISSING"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Send(HttpMethod.Get, $"/template?role=Staff&universityId={target}", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Preview(staff, target, Workbook("STAFF"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Send(HttpMethod.Get, $"/template?role=Student&universityId={target}", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Send(HttpMethod.Get, $"/template?role=Student&universityId={target}", staff)).StatusCode);
        var lecturer = await app.Actor(UserRole.Lecturer);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Preview(lecturer, target, Workbook("LECTURER"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Send(HttpMethod.Get, $"/template?role=Staff&universityId={Guid.NewGuid()}", admin)).StatusCode);
        await using var db = app.Database();
        (await db.Universities.FindAsync(target))!.Status = UniversityStatus.Inactive;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Preview(admin, target, Workbook("INACTIVE"))).StatusCode);
        Assert.Equal(0, await db.Set<AccountImportBatch>().CountAsync());
    }

    [Fact]
    public async Task DuplicateRowsCannotCommitAndMalformedPhotoZipIsRejected()
    {
        using var app = new Harness();
        var admin = await app.Actor(UserRole.Admin);
        var target = await app.Target(admin.UniversityId!.Value);
        var preview = await Data(await app.Preview(admin, target, Workbook("DUPLICATE", duplicate: true)));
        Assert.Equal("Invalid", preview.GetProperty("status").GetString());
        Assert.Equal(2, preview.GetProperty("errorRows").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await app.Send(HttpMethod.Post, $"/{preview.GetProperty("batchId").GetGuid()}/commit", admin,
            JsonContent.Create(new { operationId = Guid.NewGuid(), expectedRevision = preview.GetProperty("revision").GetGuid() }))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Preview(admin, target, Workbook("PHOTO"), photos: true)).StatusCode);
    }

    [Theory]
    [InlineData("admin-status")]
    [InlineData("staff-owned-batch")]
    [InlineData("admin-session")]
    [InlineData("university-status")]
    [InlineData("duplicate")]
    public async Task WorkerRevalidatesBeforeCreatingAnyAccounts(string change)
    {
        using var app = new Harness();
        var admin = await app.Actor(UserRole.Admin);
        var target = await app.Target(admin.UniversityId!.Value);
        var code = "AR" + Guid.NewGuid().ToString("N")[..12];
        var preview = await Data(await app.Preview(admin, target, Workbook(code)));
        var id = preview.GetProperty("batchId").GetGuid();
        Assert.Equal(HttpStatusCode.Accepted, (await app.Send(HttpMethod.Post, $"/{id}/commit", admin,
            JsonContent.Create(new { operationId = Guid.NewGuid(), expectedRevision = preview.GetProperty("revision").GetGuid() }))).StatusCode);
        var unauthorizedCreator = change == "staff-owned-batch" ? await app.Actor(UserRole.Staff) : null;
        await using (var db = app.Database())
        {
            var current = (await db.AppUsers.FindAsync(admin.UserId))!;
            if (change == "admin-status") { current.Status = UserStatus.Inactive; }
            if (unauthorizedCreator is not null)
            {
                // Even a persisted job with a Staff creator must never create Staff accounts.
                (await db.Set<AccountImportBatch>().FindAsync(id))!.CreatedBy = unauthorizedCreator.UserId;
            }
            if (change == "admin-session") { current.SecurityVersion++; }
            if (change == "university-status") { (await db.Universities.FindAsync(target))!.Status = UniversityStatus.Inactive; }
            if (change == "duplicate")
            { db.Add(new AppUser { UniversityId = target, Role = UserRole.Staff, FullName = "Existing", UserCode = code + "1", Email = code + "1@example.invalid" }); }
            await db.SaveChangesAsync();
        }
        await app.Process();
        await using var verify = app.Database();
        var batch = await verify.Set<AccountImportBatch>().Include(item => item.Rows).SingleAsync(item => item.BatchId == id);
        Assert.Equal("Rejected", batch.Status);
        Assert.All(batch.Rows, row => Assert.Null(row.UserId));
        Assert.False(await verify.AppUsers.AnyAsync(user => user.UserCode == code + "2"));
        Assert.False(await verify.Set<CredentialEmail>().AnyAsync());
    }

    private static byte[] Workbook(string code, bool duplicate = false, bool embedded = false)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Staffs");
        var headers = new[] { "UserCode", "FullName", "Email", "DateOfBirth", "Gender", "Phone" };
        for (var i = 0; i < headers.Length; i++) { sheet.Cell(1, i + 1).SetValue(headers[i]); }
        for (var row = 2; row <= 3; row++)
        {
            var value = code + (duplicate ? 1 : row - 1);
            sheet.Cell(row, 1).SetValue(value); sheet.Cell(row, 2).SetValue("Imported Staff"); sheet.Cell(row, 3).SetValue(value + "@example.invalid");
        }
        if (embedded)
        {
            sheet.Cell(1, 7).SetValue("Photo");
            using var image = new MemoryStream(UserPhotoTests.Png()); sheet.AddPicture(image).MoveTo(sheet.Cell(2, 7));
        }
        using var stream = new MemoryStream(); book.SaveAs(stream); return stream.ToArray();
    }

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private sealed class Harness : IDisposable
    {
        public UserPhotoTests.Storage Photos { get; } = new();
        private readonly AudioApiFactory factory = new();
        private readonly WebApplicationFactory<Program> application;
        public HttpClient Client { get; }
        public IServiceProvider Services => application.Services;
        public Harness()
        {
            application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IUserPhotoStorage>(); services.AddSingleton<IUserPhotoStorage>(Photos);
                foreach (var worker in services.Where(item => item.ImplementationType == typeof(AccountImportWorker)).ToList())
                { services.Remove(worker); }
            }));
            Client = application.CreateClient();
        }
        public LearnAbleDbContext Database() => new(factory.DatabaseOptions);
        public async Task<AppUser> Actor(UserRole role)
        {
            await using var db = Database();
            var user = new AppUser { Role = role, UniversityId = await db.Universities.Where(item => item.Status == UniversityStatus.Active).Select(item => item.UniversityId).FirstAsync(),
                UserCode = Guid.NewGuid().ToString("N")[..15], Email = Guid.NewGuid().ToString("N") + "@example.invalid", FullName = "Import actor" };
            db.Add(user); await db.SaveChangesAsync(); return user;
        }
        public async Task<Guid> Target(Guid other)
        {
            await using var db = Database();
            return await db.Universities.Where(item => item.Status == UniversityStatus.Active && item.UniversityId != other).Select(item => item.UniversityId).FirstAsync();
        }
        public async Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser actor, HttpContent? body = null)
        {
            using var request = new HttpRequestMessage(method, "/api/v1/account-imports" + path) { Content = body };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", StaffManagementApiTests.Token(actor));
            return await Client.SendAsync(request);
        }
        public Task<HttpResponseMessage> Preview(AppUser actor, Guid? target, byte[] bytes, bool photos = false, byte[]? photoBytes = null)
        {
            var form = new MultipartFormDataContent();
            form.Add(new StringContent("Staff"), "Role");
            if (target.HasValue) { form.Add(new StringContent(target.Value.ToString()), "UniversityId"); }
            form.Add(new ByteArrayContent(bytes), "File", "staff.xlsx");
            if (photos) { form.Add(new ByteArrayContent(new byte[] { 1 }), "PhotosZip", "photos.zip"); }
            if (photoBytes is not null) { form.Add(new ByteArrayContent(photoBytes), "PhotosZip", "photos.zip"); }
            return Send(HttpMethod.Post, "/preview", actor, form);
        }
        public async Task Process()
        {
            await using var scope = Services.CreateAsyncScope();
            Assert.True(await scope.ServiceProvider.GetRequiredService<IAccountImportProcessor>().ProcessNextAsync(default));
        }
        public void Dispose() { Client.Dispose(); application.Dispose(); factory.Dispose(); }
    }
}
