using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using LearnAble.BE.Repositories.Interfaces;
using Npgsql;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class AccountImportTests
{
    [Fact]
    public Task StudentImportAndOneTimeCredentialsWorkInMemory() => RunAsync(null);
    [Fact]
    public Task StudentImportDerivesMissingIntakeYear() => RunAsync(null, omitIntakeYear: true);
    [Fact]
    public Task StudentImportIncludesPhotosAndRetainsMissingPhotos() => RunAsync(null, "Student", true);
    [Theory]
    [InlineData("Lecturer")]
    [InlineData("Examiner")]
    public Task OtherRolesImportZipPhotos(string role) => RunAsync(null, role, true);
    [Theory]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    [InlineData("Examiner")]
    public Task EmbeddedPhotosPreviewCommitAndCleanupWorkForStaffManagedRoles(string role) => RunAsync(null, role, true, true);
    [Theory]
    [InlineData("Lecturer")]
    [InlineData("Examiner")]
    public Task OtherRolesImportWithCorrectProfiles(string role) => RunAsync(null, role);
    [PostgresExamFact]
    public async Task StudentImportAndOneTimeCredentialsWorkOnPostgres()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("127.0.0.1", settings.Host);
        Assert.StartsWith("learnable_exam_check_", settings.Database);
        await RunAsync(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options, "Student", true);
    }
    private static string Token(AppUser user) => new JwtService(Options.Create(new JwtSettings
    {
        Secret = AudioApiFactory.Secret,
        Issuer = "AudioTests",
        Audience = "AudioTests",
        AccessTokenExpiryMinutes = 60
    })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId, user.SecurityVersion, false);
    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"HTTP {(int)response.StatusCode}: {content}");
        return JsonDocument.Parse(content).RootElement.GetProperty("data").Clone();
    }
    private static async Task RunAsync(DbContextOptions<LearnAbleDbContext>? options, string role = "Student", bool withPhotos = false, bool embeddedPhotos = false, bool omitIntakeYear = false)
    {
        using var factory = options is null ? new AudioApiFactory() : new AudioApiFactory(options);
        var photoStorage = new UserPhotoTests.Storage();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IUserPhotoStorage>(); services.AddSingleton<IUserPhotoStorage>(photoStorage);
            // Drive the import processor explicitly and inspect queued credentials
            // before delivery. A local Email:Enabled setting must not let the mail
            // worker claim these emails or send fixture credentials to real SES.
            foreach (var worker in services.Where(x => x.ImplementationType == typeof(AccountImportWorker) ||
                x.ImplementationType == typeof(CredentialEmailWorker)).ToList())
            { services.Remove(worker); }
        }));
        using var client = app.CreateClient();
        AppUser staff, otherStaff;
        string majorCode, curriculumCode, departmentCode;
        short year;
        await using (var database = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var curriculum = await database.Curriculums.Include(curriculum => curriculum.Major).ThenInclude(major => major.Department)
                .FirstAsync(curriculum => curriculum.Status == CurriculumStatus.Active);
            departmentCode = curriculum.Major.Department.DepartmentCode; majorCode = curriculum.Major.MajorCode; curriculumCode = curriculum.CurriculumCode; year = curriculum.IntakeYear;
            AppUser NewStaff() => new()
            {
                Role = UserRole.Staff,
                UniversityId = curriculum.Major.Department.UniversityId,
                UserCode = Guid.NewGuid().ToString("N")[..15],
                Email = $"{Guid.NewGuid():N}@example.invalid",
                FullName = "Import Staff"
            };
            staff = NewStaff(); otherStaff = NewStaff(); database.AddRange(staff, otherStaff); await database.SaveChangesAsync();
        }
        async Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser user, HttpContent? body = null)
        {
            var request = new HttpRequestMessage(method, "/api/v1/account-imports" + path) { Content = body };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user));
            return await client.SendAsync(request);
        }
        var template = await Send(HttpMethod.Get, "/template?role=" + role, staff);
        Assert.Equal(HttpStatusCode.OK, template.StatusCode);
        var templateBytes = await template.Content.ReadAsByteArrayAsync();
        var codePrefix = "IM" + Guid.NewGuid().ToString("N")[..10];
        byte[] Workbook(bool duplicate = false, bool formula = false)
        {
            using var book = new XLWorkbook(new MemoryStream(templateBytes));
            Assert.DoesNotContain(book.Worksheets, sheet => sheet.Name == "Implementation Plan");
            var sheet = book.Worksheet(role + "s");
            var columns = sheet.Row(1).CellsUsed().ToDictionary(cell => cell.GetString(), cell => cell.Address.ColumnNumber);
            for (var i = 0; i < 2; i++)
            {
                void Set(string field, string value) => sheet.Cell(i + 2, columns[field]).SetValue(value);
                Set("UserCode", codePrefix + (duplicate ? "1" : (i + 1).ToString()));
                Set("FullName", "Import User " + (i + 1)); Set("Email", $"{codePrefix}{i + 1}@example.invalid");
                Set("DateOfBirth", "2005-01-02"); Set("Phone", "0000000000");
                if (role == "Student")
                {
                    Set("MajorCode", majorCode); Set("CurriculumCode", curriculumCode);
                    if (!omitIntakeYear) sheet.Cell(i + 2, columns["IntakeYear"]).SetValue(year);
                }
                if (role == "Lecturer") { Set("DepartmentCode", departmentCode); Set("AcademicRank", "Lecturer"); }
            }
            if (formula) { sheet.Cell(2, 2).FormulaA1 = "1+1"; }
            if (embeddedPhotos)
            {
                using var image = new MemoryStream(UserPhotoTests.Png());
                sheet.AddPicture(image).MoveTo(sheet.Cell(2, columns["Photo"]));
            }
            using var output = new MemoryStream(); book.SaveAs(output); return output.ToArray();
        }
        async Task<HttpResponseMessage> Preview(byte[] bytes)
        {
            var form = new MultipartFormDataContent(); form.Add(new StringContent(role), "Role");
            form.Add(new ByteArrayContent(bytes), "File", "accounts.xlsx");
            if (withPhotos && !embeddedPhotos) { form.Add(new ByteArrayContent(UserPhotoTests.Zip((codePrefix + "1.png", UserPhotoTests.Png()))), "PhotosZip", "photos.zip"); }
            return await Send(HttpMethod.Post, "/preview", staff, form);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Preview(Workbook(formula: true))).StatusCode);
        var invalid = await Data(await Preview(Workbook(duplicate: true)));
        Assert.Equal("Invalid", invalid.GetProperty("status").GetString());
        Assert.Equal(2, invalid.GetProperty("errorRows").GetInt32());
        var invalidCommit = await Send(HttpMethod.Post, $"/{invalid.GetProperty("batchId").GetGuid()}/commit", staff,
            System.Net.Http.Json.JsonContent.Create(new { operationId = Guid.NewGuid(), expectedRevision = invalid.GetProperty("revision").GetGuid() }));
        Assert.Equal(HttpStatusCode.Conflict, invalidCommit.StatusCode);
        var preview = await Data(await Preview(Workbook()));
        Assert.Equal("Preview", preview.GetProperty("status").GetString());
        Assert.Equal(0, preview.GetProperty("errorRows").GetInt32());
        if (withPhotos)
        {
            var previewRows = preview.GetProperty("rows").EnumerateArray().ToList();
            Assert.Equal("Ready", previewRows[0].GetProperty("photoStatus").GetString());
            Assert.Equal("Missing", previewRows[1].GetProperty("photoStatus").GetString());
        }
        var id = preview.GetProperty("batchId").GetGuid(); var revision = preview.GetProperty("revision").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/{id}", otherStaff)).StatusCode);
        var operationId = Guid.NewGuid();
        var request = new { operationId, expectedRevision = revision };
        var commit = await Send(HttpMethod.Post, $"/{id}/commit", staff, System.Net.Http.Json.JsonContent.Create(request));
        Assert.Equal(HttpStatusCode.Accepted, commit.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Send(HttpMethod.Post, $"/{id}/commit", staff, System.Net.Http.Json.JsonContent.Create(request))).StatusCode);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<LearnAble.BE.Services.Interfaces.IAccountImportProcessor>().ProcessNextAsync(default));
        }
        var result = await Data(await Send(HttpMethod.Get, $"/{id}", staff));
        Assert.Equal("Committed", result.GetProperty("status").GetString());
        Assert.False(result.GetProperty("credentialsAvailable").GetBoolean());
        if (withPhotos)
        {
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/{id}/rows/2/photo", staff)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/{id}/rows/2/photo", otherStaff)).StatusCode);
            await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
            var importedId = await db.AppUsers.Where(u => u.UserCode == codePrefix + "1").Select(u => u.UserId).SingleAsync();
            var photo = await db.Set<UserPhoto>().Include(p => p.Upload).SingleAsync(p => p.UserId == importedId);
            Assert.Equal("Attached", photo.Upload.Status);
            Assert.True(photoStorage.Objects.ContainsKey(photo.Upload.ObjectKey));
            photo.Upload.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
            await using var photoScope = app.Services.CreateAsyncScope();
            await photoScope.ServiceProvider.GetRequiredService<LearnAble.BE.Services.Interfaces.IAccountImportProcessor>().PurgeAsync(default);
            Assert.True(photoStorage.Objects.ContainsKey(photo.Upload.ObjectKey));
            Assert.False(await db.Set<UserPhoto>().AnyAsync(p => p.User.UserCode == codePrefix + "2"));
        }
        var passwords = new List<string>();
        await using (var database = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var users = await database.AppUsers.Where(user => user.UserCode.StartsWith(codePrefix)).OrderBy(user => user.UserCode).ToListAsync();
            Assert.Equal(2, users.Count);
            var emailProtector = app.Services.GetRequiredService<LearnAble.BE.Services.Interfaces.IEmailPayloadProtector>();
            foreach (var user in users)
            {
                var queued = await database.Set<CredentialEmail>().SingleAsync(x => x.UserId == user.UserId);
                var password = JsonSerializer.Deserialize<CredentialEmailPayload>(emailProtector.Unprotect(queued.Id, queued.EncryptedPayload!))!.Secret;
                passwords.Add(password);
                Assert.Equal(8, password.Length);
                Assert.True(BCrypt.Net.BCrypt.Verify(password, user.PasswordHash));
                Assert.False(user.MustChangePassword);
                Assert.Equal("Pending", queued.Status);
                Assert.Equal("0000000000", user.Phone);
                Assert.Equal(Enum.Parse<UserRole>(role), user.Role);
                Assert.Equal(role == "Student", await database.StudentProfiles.AnyAsync(profile => profile.UserId == user.UserId));
                if (role == "Student")
                    Assert.Equal(year, await database.StudentProfiles.Where(profile => profile.UserId == user.UserId).Select(profile => profile.IntakeYear).SingleAsync());
                Assert.Equal(role == "Lecturer", await database.LecturerProfiles.AnyAsync(profile => profile.UserId == user.UserId));
                Assert.False(queued.EncryptedPayload!.Contains(password));
            }
            Assert.Equal(2, passwords.Distinct().Count());
            var batch = await database.Set<AccountImportBatch>().FindAsync(id);
            Assert.Null(batch!.CredentialsCiphertext);
            Assert.Equal(1, await database.AuditLogs.CountAsync(log => log.EntityId == id && log.Action == "CommitAccountImport"));
            Assert.False(await database.AuditLogs.AnyAsync(log => log.EntityId == id && log.Action == "DownloadAccountImportCredentials"));
        }
        var normal = await Send(HttpMethod.Get, $"/{id}/result-file", staff);
        using var normalBook = new XLWorkbook(new MemoryStream(await normal.Content.ReadAsByteArrayAsync()));
        Assert.False(normalBook.Worksheets.SelectMany(sheet => sheet.CellsUsed()).Any(cell => passwords.Contains(cell.GetString())));
        Assert.Equal(HttpStatusCode.Gone, (await Send(HttpMethod.Post, $"/{id}/credentials/download", staff)).StatusCode);
        if (role == "Student")
        {
            var login = await Data(await client.PostAsync("/api/v1/auth/login", System.Net.Http.Json.JsonContent.Create(new
            {
                identifier = codePrefix + "1",
                password = passwords[0]
            })));
            Assert.False(login.GetProperty("mustChangePassword").GetBoolean());
            var accessToken = login.GetProperty("accessToken").GetString();
            async Task<HttpResponseMessage> AsStudent(HttpMethod method, string path, string? bearer, HttpContent? content = null)
            {
                var message = new HttpRequestMessage(method, path) { Content = content };
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
                return await client.SendAsync(message);
            }
            Assert.Equal(HttpStatusCode.OK, (await AsStudent(HttpMethod.Get, "/api/v1/me/exam-schedules", accessToken)).StatusCode);
            var newPassword = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
            Assert.Equal(HttpStatusCode.OK, (await AsStudent(HttpMethod.Post, "/api/v1/auth/change-password", accessToken,
                System.Net.Http.Json.JsonContent.Create(new { currentPassword = passwords[0], newPassword }))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await AsStudent(HttpMethod.Get, "/api/v1/me/exam-schedules", accessToken)).StatusCode);
            var signedIn = await Data(await client.PostAsync("/api/v1/auth/login", System.Net.Http.Json.JsonContent.Create(new
            {
                identifier = codePrefix + "1",
                password = newPassword
            })));
            Assert.False(signedIn.GetProperty("mustChangePassword").GetBoolean());
            Assert.Equal(HttpStatusCode.OK, (await AsStudent(HttpMethod.Get, "/api/v1/me/exam-schedules", signedIn.GetProperty("accessToken").GetString())).StatusCode);
        }
        var existing = await Data(await Preview(Workbook()));
        Assert.Equal("Invalid", existing.GetProperty("status").GetString());
        if (role == "Student")
        {
            codePrefix = "IR" + Guid.NewGuid().ToString("N")[..10];
            var stale = await Data(await Preview(Workbook()));
            var staleId = stale.GetProperty("batchId").GetGuid();
            await using (var database = new LearnAbleDbContext(factory.DatabaseOptions))
            {
                database.Add(new AppUser
                {
                    UniversityId = staff.UniversityId,
                    UserCode = codePrefix + "1",
                    Email = $"{Guid.NewGuid():N}@example.invalid",
                    Role = UserRole.Examiner,
                    FullName = "Concurrent account"
                });
                await database.SaveChangesAsync();
            }
            await Data(await Send(HttpMethod.Post, $"/{staleId}/commit", staff, System.Net.Http.Json.JsonContent.Create(new
            {
                operationId = Guid.NewGuid(),
                expectedRevision = stale.GetProperty("revision").GetGuid()
            })));
            await using (var scope = app.Services.CreateAsyncScope())
            {
                Assert.True(await scope.ServiceProvider.GetRequiredService<LearnAble.BE.Services.Interfaces.IAccountImportProcessor>().ProcessNextAsync(default));
            }
            var rejected = await Data(await Send(HttpMethod.Get, $"/{staleId}", staff));
            Assert.Equal("Rejected", rejected.GetProperty("status").GetString());
            await using var verification = new LearnAbleDbContext(factory.DatabaseOptions);
            Assert.False(await verification.AppUsers.AnyAsync(user => user.UserCode == codePrefix + "2"));
            Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/{staleId}/credentials/download", staff)).StatusCode);
        }

    }
}
