using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class NotificationApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly RoomOperationClock _clock = new();
    internal sealed record Scenario(AppUser Staff, AppUser Admin, AppUser ForeignStudent, ExamScheduleBulkApiTests.Scenario Exam);

    public NotificationApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));
        _client = _application.CreateClient();
    }

    internal async Task<Scenario> Setup()
    {
        using var examApi = new ExamScheduleBulkApiTests(_factory);
        var exam = await examApi.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var otherSchool = await db.Universities.FirstAsync(school => school.UniversityId != exam.Examiner.UniversityId);
        AppUser User(UserRole role, Guid school) => new() { Role = role, UniversityId = school, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = role.ToString() };
        var staff = User(UserRole.Staff, exam.Examiner.UniversityId!.Value);
        var admin = User(UserRole.Admin, exam.Examiner.UniversityId!.Value);
        var foreign = User(UserRole.Student, otherSchool.UniversityId);
        db.AddRange(staff, admin, foreign);
        await db.SaveChangesAsync();
        return new(staff, admin, foreign, exam);
    }

    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser actor, object? body = null, string? tag = null)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (body is not null) request.Content = JsonContent.Create(body);
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
        return _client.SendAsync(request);
    }
    internal static string Tag(HttpResponseMessage response) => response.Headers.ETag!.Tag;
    internal static Task<JsonElement> Data(HttpResponseMessage response) => ExamGradingApiTests.Data(response);
    internal static object Body(IEnumerable<Guid> users, string title = "Notice", DateTimeOffset? expires = null, string? url = "/announcements") =>
        new { title, content = "Notification text", notificationType = "GeneralAnnouncement", actionUrl = url, expiresAt = expires,
            audience = new { type = "Users", userIds = users.ToArray() } };
    internal async Task<(Guid Id, string Tag)> Draft(Scenario s, object? body = null, AppUser? sender = null)
    {
        var response = await Send(HttpMethod.Post, "/notifications", sender ?? s.Staff,
            body ?? Body([s.Exam.Students[0].UserId, s.Exam.Lecturers[0].UserId]));
        var data = await Data(response);
        Assert.Equal("Draft", data.GetProperty("status").GetString());
        return (data.GetProperty("notificationId").GetGuid(), Tag(response));
    }

    [Fact]
    public async Task Draft_Preview_Publish_Read_And_Archive_Use_Actual_Recipients_And_Immutable_First_Read_Time()
    {
        var s = await Setup();
        var (id, tag) = await Draft(s);
        var student = s.Exam.Students[0];
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/me/notifications/{id}", student)).StatusCode);
        var preview = await Data(await Send(HttpMethod.Get, $"/notifications/{id}/recipients/preview", s.Staff));
        Assert.Equal(2, preview.GetProperty("totalCount").GetInt32());
        var publishedResponse = await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag);
        Assert.Equal(2, (await Data(publishedResponse)).GetProperty("recipientCount").GetInt32());
        var beforeRead = await Data(await Send(HttpMethod.Get, $"/me/notifications/{id}", student));
        Assert.False(beforeRead.TryGetProperty("audience", out _));
        Assert.Equal(1, (await Data(await Send(HttpMethod.Get, "/me/notifications/unread-count", student))).GetProperty("unreadCount").GetInt32());
        Assert.Equal(1, (await Data(await Send(HttpMethod.Patch, $"/me/notifications/{id}/read", student))).GetProperty("updatedCount").GetInt32());
        var firstRead = await Data(await Send(HttpMethod.Get, $"/me/notifications/{id}", student));
        _clock.Now = _clock.Now.AddMinutes(1);
        Assert.Equal(0, (await Data(await Send(HttpMethod.Patch, $"/me/notifications/{id}/read", student))).GetProperty("updatedCount").GetInt32());
        var secondRead = await Data(await Send(HttpMethod.Get, $"/me/notifications/{id}", student));
        Assert.Equal(firstRead.GetProperty("readAt").GetString(), secondRead.GetProperty("readAt").GetString());
        Assert.Equal(0, (await Data(await Send(HttpMethod.Get, "/me/notifications/unread-count", student))).GetProperty("unreadCount").GetInt32());
        var recipients = await Data(await Send(HttpMethod.Get, $"/notifications/{id}/recipients", s.Staff));
        Assert.Equal(2, recipients.GetProperty("totalCount").GetInt32());
        var filtered = await Data(await Send(HttpMethod.Get, $"/notifications/{id}/recipients?role=Student&search={student.UserCode}", s.Staff));
        Assert.Equal(1, filtered.GetProperty("totalCount").GetInt32());
        await Data(await Send(HttpMethod.Patch, $"/notifications/{id}/archive", s.Staff, tag: Tag(publishedResponse)));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/me/notifications/{id}", student)).StatusCode);
    }

    [Fact]
    public async Task Ownership_Staff_Scope_And_Examiner_Restrictions_Are_Enforced()
    {
        var s = await Setup();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "/notifications", s.Staff, Body([s.ForeignStudent.UserId]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/notifications", s.Exam.Examiner, Body([s.Exam.Students[0].UserId]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/notifications/recipient-candidates", s.Exam.Examiner)).StatusCode);
        var (id, tag) = await Draft(s);
        await Data(await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag));
        foreach (var user in new[] { s.Exam.Students[1], s.ForeignStudent })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/me/notifications/{id}", user)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Patch, $"/me/notifications/{id}/read", user)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/notifications/{id}/recipients", s.Exam.Students[0])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/notifications/{id}", s.Exam.Examiner)).StatusCode);
        var foreignStaff = s.Staff;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            foreignStaff = new AppUser { UniversityId = s.ForeignStudent.UniversityId, Role = UserRole.Staff, Status = UserStatus.Active,
                UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
            db.Add(foreignStaff);await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/notifications/{id}", foreignStaff)).StatusCode);
    }

    [Fact]
    public async Task Admin_Can_Send_Across_Schools_Without_Expanding_Users_Api_Access()
    {
        var s = await Setup();
        var (id, tag) = await Draft(s, Body([s.Exam.Students[0].UserId, s.ForeignStudent.UserId]), s.Admin);
        var published = await Data(await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Admin, tag: tag));
        Assert.Equal(2, published.GetProperty("recipientCount").GetInt32());
        await Data(await Send(HttpMethod.Get, $"/me/notifications/{id}", s.ForeignStudent));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/notifications/{id}", s.Staff)).StatusCode);
        var candidates = await Data(await Send(HttpMethod.Get, $"/notifications/recipient-candidates?search={s.ForeignStudent.UserCode}", s.Admin));
        Assert.Contains(candidates.GetProperty("items").EnumerateArray(), item => item.GetProperty("userId").GetGuid() == s.ForeignStudent.UserId);
        var staffCandidates = await Data(await Send(HttpMethod.Get, $"/notifications/recipient-candidates?search={s.ForeignStudent.UserCode}", s.Staff));
        Assert.Equal(0, staffCandidates.GetProperty("totalCount").GetInt32());
        var account = await Send(HttpMethod.Get, $"/users/{s.ForeignStudent.UserId}", s.Admin);
        Assert.True(account.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Draft_Edit_Delete_And_Concurrent_Preconditions_Reject_Stale_Or_Missing_Tags()
    {
        var s = await Setup();
        var (id, tag) = await Draft(s);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, $"/notifications/{id}", s.Staff, Body([s.Exam.Students[0].UserId]))).StatusCode);
        var updated = await Send(HttpMethod.Put, $"/notifications/{id}", s.Staff, Body([s.Exam.Students[0].UserId], "Updated"), tag);
        await Data(updated);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag)).StatusCode);
        await Data(await Send(HttpMethod.Delete, $"/notifications/{id}", s.Staff, tag: Tag(updated)));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/notifications/{id}", s.Staff)).StatusCode);
        (id, tag) = await Draft(s);
        var published = await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag);
        await Data(published);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/notifications/{id}", s.Staff, tag: Tag(published))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/notifications/{id}", s.Staff, Body([s.Exam.Students[0].UserId]), Tag(published))).StatusCode);
    }

    [Fact]
    public async Task Publish_Rechecks_Active_Recipients_And_Expiry_And_ReadAll_Uses_Visible_Inbox()
    {
        var s = await Setup();
        var student = s.Exam.Students[0];
        var (id, tag) = await Draft(s, Body([student.UserId, s.Exam.Students[1].UserId], expires: _clock.Now.AddMinutes(2)));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.AppUsers.SingleAsync(user => user.UserId == s.Exam.Students[1].UserId)).Status = UserStatus.Inactive;
            await db.SaveChangesAsync();
        }
        Assert.Equal(1, (await Data(await Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag))).GetProperty("recipientCount").GetInt32());
        var other = await Draft(s, Body([student.UserId]));
        await Data(await Send(HttpMethod.Post, $"/notifications/{other.Id}/publish", s.Staff, tag: other.Tag));
        _clock.Now = _clock.Now.AddMinutes(3);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/me/notifications/{id}", student)).StatusCode);
        Assert.Equal(1, (await Data(await Send(HttpMethod.Get, "/me/notifications/unread-count", student))).GetProperty("unreadCount").GetInt32());
        Assert.Equal(1, (await Data(await Send(HttpMethod.Patch, "/me/notifications/read-all", student))).GetProperty("updatedCount").GetInt32());
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Null((await check.UserNotifications.SingleAsync(receipt => receipt.NotificationId == id && receipt.UserId == student.UserId)).ReadAt);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("//example.com")]
    [InlineData("/%2fexample.com")]
    [InlineData("/\\\\example.com")]
    public async Task External_Action_Urls_Are_Rejected(string url)
    {
        var s = await Setup();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/notifications", s.Staff, Body([s.Exam.Students[0].UserId], url: url))).StatusCode);
    }

    [Fact]
    public async Task Audience_Types_System_And_University_And_Input_Validation_Are_Explicit()
    {
        var s = await Setup();
        object Request(string type, string[]? roles = null) => new { title = "Announcement", content = "Text", audience = new { type, roles } };
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/notifications", s.Staff, Request("System"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/notifications", s.Admin, Request("University"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/notifications", s.Staff, Request("Roles"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/notifications", s.Staff, Body([s.Exam.Students[0].UserId, s.Exam.Students[0].UserId]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/notifications", s.Staff, new { title = "X", content = "Y", status = "Published", audience = new { type = "University" } })).StatusCode);
        var university = await Draft(s, Request("University"));
        var roles = await Draft(s, Request("Roles", ["Student", "Lecturer"]));
        Assert.True((await Data(await Send(HttpMethod.Get, $"/notifications/{roles.Id}/recipients/preview", s.Staff))).GetProperty("totalCount").GetInt32() > 0);
        await Data(await Send(HttpMethod.Post, $"/notifications/{university.Id}/publish", s.Staff, tag: university.Tag));
        var system = await Draft(s, Request("System"), s.Admin);
        await Data(await Send(HttpMethod.Post, $"/notifications/{system.Id}/publish", s.Admin, tag: system.Tag));
        await Data(await Send(HttpMethod.Get, $"/me/notifications/{system.Id}", s.Admin));
        await Data(await Send(HttpMethod.Get, $"/me/notifications/{system.Id}", s.ForeignStudent));
    }

    public void Dispose() { _client.Dispose(); _application.Dispose(); }
}
