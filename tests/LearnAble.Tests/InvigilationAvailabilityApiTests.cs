using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class InvigilationAvailabilityApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    internal readonly RoomOperationClock Clock = new();
    internal sealed record Scenario(ExamScheduleBulkApiTests.Scenario Exam, InvigilationPeriodRequest Request, Guid PeriodId, List<Guid> SlotIds);

    public InvigilationAvailabilityApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();services.AddSingleton<TimeProvider>(Clock);
        }));
        _client = _application.CreateClient();
    }
    internal async Task<Scenario> Setup(bool open = true)
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var exam = await bulk.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var subject = await db.ExamSubjects.SingleAsync(subject => subject.ExamSubjectId == exam.Request.ExamSubjectId);
        var request = new InvigilationPeriodRequest(subject.SemesterId, "Final invigilation", "Choose free slots",
            DateOnly.FromDateTime(exam.Request.StartsAt.AddHours(7).DateTime), DateOnly.FromDateTime(exam.Request.StartsAt.AddDays(1).AddHours(7).DateTime),
            Clock.Now.AddHours(-1), Clock.Now.AddDays(1));
        var created = await Send(HttpMethod.Post, "/invigilation-periods", exam.Examiner, request);
        var id = (await Data(created)).GetProperty("periodId").GetGuid();
        var slots = await Data(await Send(HttpMethod.Post, $"/invigilation-periods/{id}/slots", exam.Examiner,
            new { slots = new[] { new { name = "Morning", startsAt = exam.Request.StartsAt, endsAt = exam.Request.EndsAt },
                new { name = "Afternoon", startsAt = exam.Request.StartsAt.AddHours(4), endsAt = exam.Request.EndsAt.AddHours(4) } } }, Tag(created)));
        if (open)
        {
            var detail = await Send(HttpMethod.Get, $"/invigilation-periods/{id}", exam.Examiner);await Data(detail);
            await Data(await Send(HttpMethod.Post, $"/invigilation-periods/{id}/open", exam.Examiner, tag: Tag(detail)));
        }
        return new(exam, request, id, slots.EnumerateArray().Select(slot => slot.GetProperty("slotId").GetGuid()).ToList());
    }
    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser actor, object? body = null, string? tag = null)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        var message = new HttpRequestMessage(method, "/api/v1" + path);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (body is not null) message.Content = JsonContent.Create(body);
        if (tag is not null) message.Headers.TryAddWithoutValidation("If-Match", tag);
        return _client.SendAsync(message);
    }
    internal static Task<JsonElement> Data(HttpResponseMessage response) => ExamGradingApiTests.Data(response);
    internal static string Tag(HttpResponseMessage response) => response.Headers.ETag!.Tag;
    internal Task<HttpResponseMessage> Own(Scenario scenario, AppUser? lecturer = null) => Send(HttpMethod.Get, $"/lecturer/invigilation-periods/{scenario.PeriodId}/availability", lecturer ?? scenario.Exam.Lecturers[0]);
    internal async Task<HttpResponseMessage> Select(Scenario scenario, List<Guid> ids, AppUser? lecturer = null, string? tag = null)
    {
        lecturer ??= scenario.Exam.Lecturers[0];
        if (tag is null) { var state = await Own(scenario, lecturer);await Data(state);tag = Tag(state); }
        return await Send(HttpMethod.Put, $"/lecturer/invigilation-periods/{scenario.PeriodId}/availability", lecturer, new { slotIds = ids }, tag);
    }

    [Fact]
    public async Task Open_Register_Preview_Replace_And_Close_Respect_Ownership_And_Independent_ETags()
    {
        var s = await Setup();var lecturer = s.Exam.Lecturers[0];
        var empty = await Own(s);await Data(empty);
        await Data(await Select(s, [s.SlotIds[1]], s.Exam.Lecturers[1]));
        var registered = await Select(s, s.SlotIds, lecturer, Tag(empty));var first = await Data(registered);
        Assert.Equal(2, first.GetProperty("slotIds").GetArrayLength());
        var replay = await Select(s, s.SlotIds);await Data(replay);Assert.Equal(Tag(registered), Tag(replay));
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Select(s, [], tag: Tag(empty))).StatusCode);
        var rows = await Data(await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}/registrations?lecturerId={lecturer.UserId}", s.Exam.Examiner));
        Assert.Equal(2, rows.GetProperty("totalCount").GetInt32());
        var candidates = await Data(await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}/slots/{s.SlotIds[0]}/candidates", s.Exam.Examiner));
        Assert.Equal(1, candidates.GetProperty("totalCount").GetInt32());
        await Data(await Select(s, [s.SlotIds[0]]));
        var other = await Data(await Own(s, s.Exam.Lecturers[1]));Assert.Single(other.GetProperty("slotIds").EnumerateArray());
        var detail = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", s.Exam.Examiner);await Data(detail);
        await Data(await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/close", s.Exam.Examiner, tag: Tag(detail)));
        var own = await Own(s);Assert.False((await Data(own)).GetProperty("canRegister").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Select(s, [], tag: Tag(own))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(2, await db.InvigilationAvailabilities.CountAsync(choice => choice.Slot.PeriodId == s.PeriodId));
    }

    [Fact]
    public async Task Draft_Slot_Crud_And_Batch_Overlap_Are_Atomic_And_Freeze_After_Open()
    {
        var s = await Setup(false);var examiner = s.Exam.Examiner;
        Assert.Equal(HttpStatusCode.NotFound, (await Own(s)).StatusCode);
        var detail = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", examiner);await Data(detail);
        var before = Tag(detail);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/slots", examiner,
            new { slots = new[] { new { name = "Overlap", startsAt = s.Exam.Request.StartsAt, endsAt = s.Exam.Request.EndsAt } } }, before)).StatusCode);
        var slot = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}/slots/{s.SlotIds[0]}", examiner);await Data(slot);
        await Data(await Send(HttpMethod.Put, $"/invigilation-periods/{s.PeriodId}/slots/{s.SlotIds[0]}", examiner,
            new { name = "Renamed", startsAt = s.Exam.Request.StartsAt, endsAt = s.Exam.Request.EndsAt }, Tag(slot)));
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/open", examiner, tag: before)).StatusCode);
        detail = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", examiner);await Data(detail);
        await Data(await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/open", examiner, tag: Tag(detail)));
        slot = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}/slots/{s.SlotIds[0]}", examiner);await Data(slot);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/invigilation-periods/{s.PeriodId}/slots/{s.SlotIds[0]}", examiner, tag: Tag(slot))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/invigilation-periods/{s.PeriodId}", examiner, s.Request, Tag(detail))).StatusCode);
    }

    [Fact]
    public async Task Registration_Windows_And_Malformed_Selections_Are_Enforced_Without_Background_Worker()
    {
        var s = await Setup();var own = await Own(s);await Data(own);
        var path = $"/lecturer/invigilation-periods/{s.PeriodId}/availability";
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, path, s.Exam.Lecturers[0], new { slotIds = s.SlotIds })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Select(s, [s.SlotIds[0], s.SlotIds[0]])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Select(s, [Guid.NewGuid()])).StatusCode);
        Clock.Now = s.Request.RegistrationOpensAt.AddTicks(-10);
        Assert.Equal(HttpStatusCode.Conflict, (await Select(s, s.SlotIds, tag: Tag(own))).StatusCode);
        Clock.Now = s.Request.RegistrationClosesAt;
        Assert.Equal(HttpStatusCode.Conflict, (await Select(s, s.SlotIds, tag: Tag(own))).StatusCode);
    }

    [Fact]
    public async Task Role_And_School_Scope_Protect_All_Operations()
    {
        var s = await Setup();
        foreach (var actor in new[] { s.Exam.Students[0], s.Exam.Lecturers[0] })
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/invigilation-periods", actor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/lecturer/invigilation-periods/{s.PeriodId}/availability", s.Exam.Examiner)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var school = await db.Universities.FirstAsync(school => school.UniversityId != s.Exam.Examiner.UniversityId);
        var foreign = new AppUser { UniversityId = school.UniversityId, Role = UserRole.Examiner, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(foreign);await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}/registrations", foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/invigilation-periods", s.Exam.Examiner, s.Request with { ExamToDate = s.Request.ExamFromDate.AddYears(1) })).StatusCode);
    }

    [Fact]
    public async Task Assigned_Time_Cannot_Be_Withdrawn_And_Busy_Lecturers_Are_Not_Candidates()
    {
        var s = await Setup();await Data(await Select(s, [s.SlotIds[0]]));
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var request = s.Exam.Request with { LecturerIds = [s.Exam.Lecturers[0].UserId, s.Exam.Lecturers[1].UserId] };
        var preview = await Data(await bulk.Send("/preview", s.Exam.Examiner, request));
        await Data(await bulk.Send("", s.Exam.Examiner, ExamScheduleBulkApiTests.Creation(request, preview.GetProperty("planHash").GetString()!)));
        // Both selected lecturers are needed; one per room. The registered lecturer is definitely assigned.
        Assert.Equal(HttpStatusCode.Conflict, (await Select(s, [])).StatusCode);
        var candidates = await Data(await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}/slots/{s.SlotIds[0]}/candidates", s.Exam.Examiner));
        Assert.Equal(0, candidates.GetProperty("totalCount").GetInt32());
        var detail = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", s.Exam.Examiner);await Data(detail);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/cancel", s.Exam.Examiner, tag: Tag(detail))).StatusCode);
    }

    [Fact]
    public async Task Draft_Period_Can_Be_Updated_And_Deleted_But_Open_Needs_A_Future_Deadline()
    {
        var s = await Setup(false);var detail = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", s.Exam.Examiner);await Data(detail);
        var changed = await Send(HttpMethod.Put, $"/invigilation-periods/{s.PeriodId}", s.Exam.Examiner,
            s.Request with { Name = "Changed", RegistrationClosesAt = Clock.Now.AddMinutes(-1), RegistrationOpensAt = Clock.Now.AddHours(-2) }, Tag(detail));
        await Data(changed);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/open", s.Exam.Examiner, tag: Tag(changed))).StatusCode);
        await Data(await Send(HttpMethod.Delete, $"/invigilation-periods/{s.PeriodId}", s.Exam.Examiner, tag: Tag(changed)));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", s.Exam.Examiner)).StatusCode);
    }

    public void Dispose() { _client.Dispose();_application.Dispose(); }
}
