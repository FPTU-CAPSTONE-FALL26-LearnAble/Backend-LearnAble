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

public sealed class ExamTimeExtensionApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    internal readonly RoomOperationClock Clock = new();
    internal sealed record Scenario(AppUser Examiner, AppUser Student, AppUser Chief, Guid AttemptId, Guid ScheduleId, Guid EnrollmentId);

    public ExamTimeExtensionApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();services.AddSingleton<TimeProvider>(Clock);
        }));
        _client = _application.CreateClient();
    }

    internal async Task<Scenario> Setup()
    {
        using var attempts = new ExamAttemptTests(_factory);
        var s = await attempts.SetupAsync();
        var session = await Data(await attempts.StartAsync(s));
        var examiner = new AppUser { UniversityId = s.Student.UniversityId, Role = UserRole.Examiner, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = "Time extension Examiner" };
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        db.Add(examiner);await db.SaveChangesAsync();
        return new(examiner, s.Student, s.Chief, session.GetProperty("attemptId").GetGuid(), s.ScheduleId, s.EnrollmentId);
    }
    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser user, object? body = null, string? tag = null)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId));
        if (body is not null) request.Content = JsonContent.Create(body);
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
        return _client.SendAsync(request);
    }
    internal static Task<JsonElement> Data(HttpResponseMessage response) => ExamGradingApiTests.Data(response);
    internal static string Tag(HttpResponseMessage response) => response.Headers.ETag!.Tag;
    internal Task<HttpResponseMessage> State(Scenario s) => Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/time-extension", s.Examiner);
    internal Task<HttpResponseMessage> Extend(Scenario s, object body, string? tag) => Send(HttpMethod.Post, $"/exam-attempts/{s.AttemptId}/time-extensions", s.Examiner, body, tag);

    [Fact]
    public async Task Extension_Updates_Both_Records_Student_Deadline_And_Receipt_And_Retry_Never_Adds_Twice()
    {
        var s = await Setup();
        var before = await State(s);var state = await Data(before);
        var oldDeadline = state.GetProperty("deadlineAt").GetDateTimeOffset();
        var operationId = Guid.NewGuid();var body = new { operationId, additionalMinutes = 15, reason = "Technical interruption" };
        var extended = await Data(await Extend(s, body, Tag(before)));
        Assert.Equal(oldDeadline.AddMinutes(15), extended.GetProperty("operation").GetProperty("deadlineAt").GetDateTimeOffset());
        Assert.Equal(15, extended.GetProperty("current").GetProperty("extraTimeMinutes").GetInt32());
        Clock.Now = oldDeadline.AddMinutes(1);
        var student = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}", s.Student));
        Assert.Equal("Active", student.GetProperty("status").GetString());
        Assert.Equal(oldDeadline.AddMinutes(15), student.GetProperty("deadlineAt").GetDateTimeOffset());
        var replay = await Data(await Extend(s, body, Tag(before)));
        Assert.Equal(extended.GetProperty("operation").ToString(), replay.GetProperty("operation").ToString());
        var receipt = await Data(await Send(HttpMethod.Post, $"/exam-attempts/{s.AttemptId}/submit", s.Student,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        Assert.Equal(oldDeadline.AddMinutes(15), receipt.GetProperty("receipt").GetProperty("deadlineAt").GetDateTimeOffset());
        var afterSubmit = await Data(await Extend(s, body, Tag(before)));
        Assert.Equal("Submitted", afterSubmit.GetProperty("current").GetProperty("status").GetString());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(15, (await db.ExamAttempts.SingleAsync(a => a.AttemptId == s.AttemptId)).ExtraTimeMinutes);
        Assert.Equal(15, (await db.ExamEnrollments.SingleAsync(e => e.EnrollmentId == s.EnrollmentId)).ExtraTimeMinutes);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Id == operationId && a.Action == "ExtendExamAttemptTime"));
    }

    [Fact]
    public async Task Invalid_Commands_Missing_Stale_Tags_And_Operation_Id_Reuse_Are_Rejected()
    {
        var s = await Setup();var before = await State(s);await Data(before);
        var id = Guid.NewGuid();var body = new { operationId = id, additionalMinutes = 5, reason = "Valid reason" };
        Assert.Equal((HttpStatusCode)428, (await Extend(s, body, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 0, reason = "Invalid" }, Tag(before))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = " " }, Tag(before))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = "Valid", deadlineAt = Clock.Now }, Tag(before))).StatusCode);
        await Data(await Extend(s, body, Tag(before)));
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(s, new { operationId = id, additionalMinutes = 10, reason = "Valid reason" }, Tag(before))).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = "New command" }, Tag(before))).StatusCode);
    }

    [Fact]
    public async Task Deadline_And_Shift_Bounds_Are_Enforced_And_Enrollment_Mismatch_Is_Not_Overwritten()
    {
        var s = await Setup();var before = await State(s);var state = await Data(before);
        var max = state.GetProperty("maxAdditionalMinutes").GetInt32();
        Assert.True(max > 0);
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = max + 1, reason = "Too long" }, Tag(before))).StatusCode);
        var accepted = await Data(await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = max, reason = "Use remaining shift" }, Tag(before)));
        Assert.Equal(0, accepted.GetProperty("current").GetProperty("maxAdditionalMinutes").GetInt32());
        before = await State(s);
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 1, reason = "Past shift" }, Tag(before))).StatusCode);
        var other = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.ExamEnrollments.SingleAsync(e => e.EnrollmentId == other.EnrollmentId)).ExtraTimeMinutes = 5;
            await db.SaveChangesAsync();
        }
        before = await State(other);
        Assert.False((await Data(before)).GetProperty("canExtend").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(other, new { operationId = Guid.NewGuid(), additionalMinutes = 1, reason = "Mismatch" }, Tag(before))).StatusCode);
    }

    [Fact]
    public async Task At_Deadline_And_After_Submission_Attempts_Cannot_Be_Reopened()
    {
        var s = await Setup();var before = await State(s);var state = await Data(before);
        Clock.Now = state.GetProperty("deadlineAt").GetDateTimeOffset();
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 10, reason = "Too late" }, Tag(before))).StatusCode);
        var session = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}", s.Student));
        Assert.Equal("Submitted", session.GetProperty("status").GetString());
        before = await State(s);
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 10, reason = "Reopen" }, Tag(before))).StatusCode);
        var cancelled = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.ExamAttempts.SingleAsync(a => a.AttemptId == cancelled.AttemptId)).Status = ExamAttemptStatus.Cancelled;
            await db.SaveChangesAsync();
        }
        before = await State(cancelled);
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(cancelled, new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = "Cancelled" }, Tag(before))).StatusCode);
    }

    [Fact]
    public async Task Only_Active_Same_School_Examiner_Can_Extend()
    {
        var s = await Setup();var before = await State(s);await Data(before);
        var path = $"/exam-attempts/{s.AttemptId}/time-extensions";
        var body = new { operationId = Guid.NewGuid(), additionalMinutes = 5, reason = "Extension" };
        foreach (var user in new[] { s.Student, s.Chief })
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, path, user, body, Tag(before))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreignSchool = await db.Universities.FirstAsync(school => school.UniversityId != s.Examiner.UniversityId);
        var foreign = new AppUser { UniversityId = foreignSchool.UniversityId, Role = UserRole.Examiner, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(foreign);await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, path, foreign, body, Tag(before))).StatusCode);
        (await db.AppUsers.SingleAsync(u => u.UserId == s.Examiner.UserId)).Status = UserStatus.Inactive;await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Extend(s, body, Tag(before))).StatusCode);
    }

    [Fact]
    public async Task Total_Extra_Time_Cannot_Exceed_1440_Even_With_A_Long_Shift()
    {
        var s = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var attempt = await db.ExamAttempts.Include(a => a.Enrollment).ThenInclude(e => e.ExamSchedule).ThenInclude(x => x.ExamShift).SingleAsync(a => a.AttemptId == s.AttemptId);
            attempt.ExtraTimeMinutes = attempt.Enrollment.ExtraTimeMinutes = 1439;
            attempt.DeadlineAt = attempt.StartedAt.AddMinutes(attempt.DurationMinutes + 1439);
            attempt.ShiftEndsAt = attempt.Enrollment.ExamSchedule.ExamShift.EndsAt = attempt.DeadlineAt.AddHours(2);
            await db.SaveChangesAsync();
        }
        var before = await State(s);
        Assert.Equal(1, (await Data(before)).GetProperty("maxAdditionalMinutes").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 2, reason = "Too much total time" }, Tag(before))).StatusCode);
        var extended = await Data(await Extend(s, new { operationId = Guid.NewGuid(), additionalMinutes = 1, reason = "Last permitted minute" }, Tag(before)));
        Assert.Equal(1440, extended.GetProperty("current").GetProperty("extraTimeMinutes").GetInt32());
    }

    public void Dispose() { _client.Dispose(); _application.Dispose(); }
}
