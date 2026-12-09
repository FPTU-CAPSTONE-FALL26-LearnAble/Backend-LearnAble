using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class RoomOperationClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2030, 10, 24, 2, 5, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class FakeAttemptStatusReader : IExamAttemptStatusReader
{
    public ConcurrentDictionary<Guid, ExamAttemptStatusDto> Statuses { get; } = new();
    public int Calls { get; private set; }

    public Task<IReadOnlyDictionary<Guid, ExamAttemptStatusDto>> GetStatusesAsync(IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken)
    {
        Calls++;
        IReadOnlyDictionary<Guid, ExamAttemptStatusDto> result = enrollmentIds.Distinct().ToDictionary(id => id,
            id => Statuses.GetValueOrDefault(id) ?? new ExamAttemptStatusDto(id, ExamAttemptProgress.Unknown));
        return Task.FromResult(result);
    }
}

public sealed partial class ExamRoomOperationTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _baseFactory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly RoomOperationClock _clock = new();
    private readonly FakeAttemptStatusReader _attempts = new();
    private sealed record Scenario(AppUser Chief, AppUser Assistant, AppUser Outsider, AppUser Examiner,
        AppUser Student, Guid ScheduleId, Guid EnrollmentId, Guid OtherEnrollmentId, Guid RoomId, DateTimeOffset Start, Guid PaperId);

    public ExamRoomOperationTests(AudioApiFactory factory)
    {
        _baseFactory = factory;
        _application = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
            services.RemoveAll<IExamAttemptStatusReader>();
            services.AddSingleton<IExamAttemptStatusReader>(_attempts);
        }));
        _client = _application.CreateClient();
    }

    private async Task<Scenario> SetupAsync(ExamScheduleStatus status = ExamScheduleStatus.Published)
    {
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var profile = await db.StudentProfiles.Include(x => x.AppUser).FirstAsync(x => x.AppUser.Status == UserStatus.Active && x.EnrollmentStatus == EnrollmentStatus.Studying);
        var student = profile.AppUser;
        var university = student.UniversityId!.Value;
        AppUser User(UserRole role)
        {
            return new AppUser { UniversityId = university, Role = role, Status = UserStatus.Active,
                UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = role.ToString() };
        }
        var chief = User(UserRole.Lecturer);
        var assistant = User(UserRole.Lecturer);
        var outsider = User(UserRole.Lecturer);
        var examiner = User(UserRole.Examiner);
        var otherStudent = User(UserRole.Student);
        var subject = await db.Subjects.FirstAsync(x => x.UniversityId == university);
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == university);
        var type = new ExamType { UniversityId = university, Code = Guid.NewGuid().ToString("N"), Name = "Room operations" };
        var exam = new ExamSubject { SubjectId = subject.SubjectId, ExamTypeId = type.ExamTypeId, SemesterId = semester.SemesterId,
            CreatedBy = examiner.UserId, Status = ExamSubjectStatus.Ready, DurationMinutes = 60, Name = "Room exam" };
        var room = new ExamRoom { UniversityId = university, RoomCode = Guid.NewGuid().ToString("N"), Name = "Operation room" };
        var start = _clock.Now.AddMinutes(-5);
        var shift = new ExamShift { ExamRoomId = room.ExamRoomId, StartsAt = start, EndsAt = start.AddHours(2), Name = "Morning" };
        var schedule = new ExamSchedule { ExamSubjectId = exam.ExamSubjectId, ExamShiftId = shift.ExamShiftId,
            EntryOpensAt = start, EntryClosesAt = start.AddMinutes(30), Status = status };
        var first = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = student.UserId };
        var second = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = otherStudent.UserId };
        db.AddRange(chief, assistant, outsider, examiner, otherStudent, type, exam, room, shift, schedule, first, second);
        foreach (var user in new[] { chief, assistant, outsider }) db.Add(new LecturerProfile { UserId = user.UserId });
        var paper = ExamAttemptTestData.AddPublishedPaper(db, exam, type, chief);
        db.Add(new StudentProfile { UserId = otherStudent.UserId, MajorId = profile.MajorId, CurriculumId = profile.CurriculumId });
        db.Add(new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId, LecturerId = chief.UserId, AssignmentRole = InvigilatorRole.Chief });
        db.Add(new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId, LecturerId = assistant.UserId, AssignmentRole = InvigilatorRole.Assistant });
        for (var column = 1; column <= 4; column++)
        {
            var seat = new RoomSeat { ExamRoomId = room.ExamRoomId, SeatCode = $"A{column}", RowNumber = 1, ColumnNumber = column, HasComputer = true, IsAvailable = column != 4 };
            db.Add(seat);
            if (column <= 2) db.Add(new StudentExamSheet { EnrollmentId = column == 1 ? first.EnrollmentId : second.EnrollmentId, SeatId = seat.SeatId });
        }
        if (status == ExamScheduleStatus.Open)
        {
            schedule.OpenedAt = start;
            schedule.OpenedBy = chief.UserId;
        }
        await db.SaveChangesAsync();
        foreach (var id in new[] { first.EnrollmentId, second.EnrollmentId })
            _attempts.Statuses[id] = new ExamAttemptStatusDto(id, ExamAttemptProgress.NotStarted);
        return new Scenario(chief, assistant, outsider, examiner, student, schedule.ExamScheduleId,
            first.EnrollmentId, second.EnrollmentId, room.ExamRoomId, start, paper.PaperId);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser? user, object? body = null, string? ifMatch = null)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }
        if (body is not null) request.Content = JsonContent.Create(body);
        if (user is not null)
        {
            var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
                Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
                .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private static string AttendancePath(Scenario scenario, string action) =>
        $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{scenario.EnrollmentId}/{action}";
    private static string OpenPath(Scenario scenario) => $"/lecturer/exam-schedules/{scenario.ScheduleId}/open";
    private Task<HttpResponseMessage> OpenAsync(Scenario scenario, AppUser user) =>
        SendAsync(HttpMethod.Post, OpenPath(scenario), user, new { examPaperId = scenario.PaperId });
    private static string EntryPath(Scenario scenario) => $"/me/exam-schedules/{scenario.ScheduleId}/entry-status";

    [Fact]
    public async Task FullFlow_CheckIn_Wait_Open_Start_Submit_CheckOut()
    {
        var scenario = await SetupAsync();
        var blocked = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("NotCheckedIn", blocked.GetProperty("state").GetString());
        Assert.False(blocked.GetProperty("canEnterWaitingRoom").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(blocked.GetProperty("announcementText").GetString()));
        var attendance = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Assistant));
        Assert.Equal(scenario.Assistant.UserId, attendance.GetProperty("checkedInBy").GetGuid());
        var waiting = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("WaitingForOpen", waiting.GetProperty("state").GetString());
        Assert.True(waiting.GetProperty("canEnterWaitingRoom").GetBoolean());
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        var ready = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("ReadyToStart", ready.GetProperty("state").GetString());
        Assert.True(ready.GetProperty("canStartExam").GetBoolean());
        var attemptId = Guid.NewGuid();
        _attempts.Statuses[scenario.EnrollmentId] = new(scenario.EnrollmentId, ExamAttemptProgress.InProgress, attemptId);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-out"), scenario.Assistant)).StatusCode);
        _attempts.Statuses[scenario.EnrollmentId] = new(scenario.EnrollmentId, ExamAttemptProgress.Submitted, attemptId);
        var completed = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-out"), scenario.Assistant));
        Assert.Equal("CheckedOut", completed.GetProperty("attendanceStatus").GetString());
        Assert.Equal(scenario.Assistant.UserId, completed.GetProperty("checkedOutBy").GetGuid());
        var finished = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("CheckedOut", finished.GetProperty("state").GetString());
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Null((await db.ExamEnrollments.FindAsync(scenario.EnrollmentId))!.RecordingConsentAt);
        Assert.Equal(3, await db.AuditLogs.CountAsync(x => x.ActorId == scenario.Assistant.UserId || x.ActorId == scenario.Chief.UserId));
    }

    [Fact]
    public async Task CheckIn_IsIndividualAndIdempotent_AndSeatMapContainsEmptySeats()
    {
        var scenario = await SetupAsync();
        var first = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Assistant));
        _clock.Now = _clock.Now.AddMinutes(1);
        var again = await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        Assert.Equal(first.GetProperty("checkedInAt").GetString(), again.GetProperty("checkedInAt").GetString());
        Assert.Equal(scenario.Assistant.UserId, again.GetProperty("checkedInBy").GetGuid());
        var map = await DataAsync(await SendAsync(HttpMethod.Get, $"/lecturer/exam-schedules/{scenario.ScheduleId}/seat-map", scenario.Assistant));
        var seats = map.GetProperty("seats").EnumerateArray().ToList();
        Assert.Equal(4, seats.Count);
        Assert.Equal(2, seats.Count(x => x.GetProperty("student").ValueKind == JsonValueKind.Null));
        var other = seats.Single(x => x.GetProperty("seatCode").GetString() == "A2").GetProperty("student");
        Assert.Equal("NotCheckedIn", other.GetProperty("attendanceStatus").GetString());
        var list = await DataAsync(await SendAsync(HttpMethod.Get,
            $"/lecturer/exam-schedules/{scenario.ScheduleId}/students?pageSize=1&attendanceStatus=Present", scenario.Chief));
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(scenario.EnrollmentId, list.GetProperty("items")[0].GetProperty("enrollmentId").GetGuid());
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "CheckIn" && (x.ActorId == scenario.Chief.UserId || x.ActorId == scenario.Assistant.UserId)).ToListAsync());
    }

    [Fact]
    public async Task UndoCheckInAllowedBeforeOpening_ButLockedAfterOpening()
    {
        var scenario = await SetupAsync();
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        var undone = await DataAsync(await SendAsync(HttpMethod.Delete, AttendancePath(scenario, "check-in"), scenario.Assistant));
        Assert.Equal(JsonValueKind.Null, undone.GetProperty("checkedInAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, undone.GetProperty("checkedInBy").ValueKind);
        Assert.Equal("NotCheckedIn", undone.GetProperty("attendanceStatus").GetString());
        var state = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("NotCheckedIn", state.GetProperty("state").GetString());
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Assistant));
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        _attempts.Statuses[scenario.EnrollmentId] = new(scenario.EnrollmentId, ExamAttemptProgress.InProgress, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, AttendancePath(scenario, "check-in"), scenario.Chief)).StatusCode);
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var audit = await db.AuditLogs.SingleAsync(x => x.Action == "UndoCheckIn" && x.ActorId == scenario.Assistant.UserId);
        Assert.Equal(scenario.Assistant.UserId, audit.ActorId);
        Assert.Contains("CheckedInAt", audit.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyAssignedLecturersCanOperate_AndOnlyChiefCanOpen()
    {
        var scenario = await SetupAsync();
        var list = $"/lecturer/exam-schedules/{scenario.ScheduleId}/students";
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, list, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, list, scenario.Examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, list, scenario.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, list, scenario.Outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await OpenAsync(scenario, scenario.Assistant)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await OpenAsync(scenario, scenario.Examiner)).StatusCode);
        var opened = await DataAsync(await OpenAsync(scenario, scenario.Chief));
        Assert.Equal(scenario.Chief.UserId, opened.GetProperty("openedBy").GetGuid());
    }

    [Fact]
    public async Task CheckInAfterOpeningIsLocked_BeforeEntryCutoff()
    {
        var scenario = await SetupAsync();
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        _clock.Now = scenario.Start.AddMinutes(29);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Assistant)).StatusCode);
        _clock.Now = scenario.Start.AddMinutes(30);
        var other = $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{scenario.OtherEnrollmentId}/check-in";
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, other, scenario.Assistant)).StatusCode);
        var entry = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("NotCheckedIn", entry.GetProperty("state").GetString());
        Assert.False(entry.GetProperty("canStartExam").GetBoolean());
    }

    [Fact]
    public async Task ExistingAttemptResumesAfterEntryCloses_AndOpeningDoesNotResetTime()
    {
        var scenario = await SetupAsync();
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        var first = await DataAsync(await OpenAsync(scenario, scenario.Chief));
        _clock.Now = scenario.Start.AddMinutes(45);
        var again = await DataAsync(await OpenAsync(scenario, scenario.Chief));
        Assert.Equal(first.GetProperty("openedAt").GetString(), again.GetProperty("openedAt").GetString());
        var attemptId = Guid.NewGuid();
        _attempts.Statuses[scenario.EnrollmentId] = new(scenario.EnrollmentId, ExamAttemptProgress.InProgress, attemptId);
        var entry = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("InProgress", entry.GetProperty("state").GetString());
        Assert.Equal(attemptId, entry.GetProperty("attemptId").GetGuid());
        Assert.False(entry.GetProperty("canStartExam").GetBoolean());
    }

    [Fact]
    public async Task MissingAttemptIntegrationFailsClosed_WithoutChangingAttendance()
    {
        var scenario = await SetupAsync();
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        _attempts.Statuses.Clear();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SendAsync(HttpMethod.Delete, AttendancePath(scenario, "check-in"), scenario.Chief)).StatusCode);
        await DataAsync(await OpenAsync(scenario, scenario.Chief));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-out"), scenario.Chief)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student)).StatusCode);
        var list = await DataAsync(await SendAsync(HttpMethod.Get, $"/lecturer/exam-schedules/{scenario.ScheduleId}/students", scenario.Chief));
        Assert.All(list.GetProperty("items").EnumerateArray(), x => Assert.Equal("Unknown", x.GetProperty("attemptProgress").GetString()));
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.Equal(ExamAttendanceStatus.Present, (await db.StudentExamSheets.SingleAsync(x => x.EnrollmentId == scenario.EnrollmentId)).AttendanceStatus);
    }

    [Fact]
    public async Task DefaultReaderNeverPretendsNoAttemptExists()
    {
        var reader = new UnavailableExamAttemptStatusReader();
        var id = Guid.NewGuid();
        var result = await reader.GetStatusesAsync(new[] { id }, CancellationToken.None);
        Assert.Equal(ExamAttemptProgress.Unknown, result[id].Progress);
    }

    [Fact]
    public async Task WrongEnrollmentForeignUniversityAndCancelledAssignmentAreBlocked()
    {
        var scenario = await SetupAsync();
        var other = await SetupAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put,
            $"/lecturer/exam-schedules/{scenario.ScheduleId}/enrollments/{other.EnrollmentId}/check-in", scenario.Chief)).StatusCode);
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var foreignUniversity = await db.Universities.FirstAsync(x => x.UniversityId != scenario.Chief.UniversityId);
        var foreign = new AppUser { UniversityId = foreignUniversity.UniversityId, Role = UserRole.Lecturer,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(foreign);
        db.Add(new LecturerProfile { UserId = foreign.UserId });
        var assignment = await db.InvigilatorAssignments.SingleAsync(x => x.ExamScheduleId == scenario.ScheduleId && x.LecturerId == scenario.Assistant.UserId);
        assignment.Status = InvigilatorAssignmentStatus.Cancelled;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/lecturer/exam-schedules/{scenario.ScheduleId}/seat-map", foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, $"/lecturer/exam-schedules/{scenario.ScheduleId}/students", scenario.Assistant)).StatusCode);
        var otherStudent = await db.ExamEnrollments.Include(x => x.Student).ThenInclude(x => x.AppUser)
            .SingleAsync(x => x.EnrollmentId == other.OtherEnrollmentId);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, EntryPath(scenario), otherStudent.Student.AppUser)).StatusCode);
        var admin = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Staff && x.Status == UserStatus.Active);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, $"/lecturer/exam-schedules/{scenario.ScheduleId}/students", admin)).StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(30)]
    public async Task CannotOpenBeforeStartOrAtEntryCutoff(int minutes)
    {
        var scenario = await SetupAsync();
        _clock.Now = scenario.Start.AddMinutes(minutes);
        Assert.Equal(HttpStatusCode.Conflict, (await OpenAsync(scenario, scenario.Chief)).StatusCode);
    }

    [Theory]
    [InlineData(ExamScheduleStatus.Draft)]
    [InlineData(ExamScheduleStatus.Cancelled)]
    [InlineData(ExamScheduleStatus.Closed)]
    public async Task UnavailableScheduleCannotCheckInOrOpen(ExamScheduleStatus status)
    {
        var scenario = await SetupAsync(status);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await OpenAsync(scenario, scenario.Chief)).StatusCode);
        var state = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(scenario), scenario.Student));
        Assert.Equal("Unavailable", state.GetProperty("state").GetString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
    }
}
