using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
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

public sealed partial class ExamScheduleBulkApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly RoomOperationClock _clock = new();
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal sealed record Scenario(AppUser Examiner, List<AppUser> Lecturers, List<AppUser> Students, BulkExamScheduleRequest Request);

    public ExamScheduleBulkApiTests(AudioApiFactory factory)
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
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var profile = await db.StudentProfiles.Include(student => student.AppUser).FirstAsync(student => student.AppUser.Status == UserStatus.Active);
        var university = profile.AppUser.UniversityId!.Value;
        AppUser User(UserRole role) => new() { UniversityId = university, Role = role, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = role.ToString() };
        var examiner = User(UserRole.Examiner);
        var lecturers = Enumerable.Range(0, 3).Select(_ => User(UserRole.Lecturer)).ToList();
        var students = Enumerable.Range(0, 5).Select(_ => User(UserRole.Student)).ToList();
        db.Add(examiner);
        foreach (var lecturer in lecturers)
        {
            db.AddRange(lecturer, new LecturerProfile { UserId = lecturer.UserId });
        }
        foreach (var student in students)
        {
            db.AddRange(student, new StudentProfile { UserId = student.UserId, MajorId = profile.MajorId,
                CurriculumId = profile.CurriculumId, IntakeYear = profile.IntakeYear });
        }
        var start = _clock.Now.AddDays(10);
        var semester = new Semester { UniversityId = university, SemesterCode = Guid.NewGuid().ToString("N")[..8],
            StartDate = DateOnly.FromDateTime(start.AddDays(-1).DateTime), EndDate = DateOnly.FromDateTime(start.AddDays(20).DateTime) };
        var type = new ExamType { UniversityId = university, Code = Guid.NewGuid().ToString("N"), Name = "Bulk scheduling" };
        var subject = await db.Subjects.FirstAsync(subject => subject.UniversityId == university);
        var exam = new ExamSubject { SubjectId = subject.SubjectId, SemesterId = semester.SemesterId, ExamTypeId = type.ExamTypeId,
            CreatedBy = examiner.UserId, Name = "Bulk exam", DurationMinutes = 60, Status = ExamSubjectStatus.Ready };
        db.AddRange(semester, type, exam);
        var rooms = new List<Guid>();
        foreach (var count in new[] { 3, 2, 1 })
        {
            var room = new ExamRoom { UniversityId = university, RoomCode = Guid.NewGuid().ToString("N")[..12], Name = "Bulk room" };
            rooms.Add(room.ExamRoomId);
            db.Add(room);
            for (var seat = 1; seat <= count; seat++)
            {
                db.Add(new RoomSeat { ExamRoomId = room.ExamRoomId, SeatCode = $"S{seat}", RowNumber = 1,
                    ColumnNumber = seat, HasComputer = true, HasCamera = true });
            }
        }
        ExamAttemptTestData.AddPublishedPaper(db, exam, type, lecturers[0]);
        await db.SaveChangesAsync();
        return new Scenario(examiner, lecturers, students, new BulkExamScheduleRequest(Guid.NewGuid(), exam.ExamSubjectId,
            "Morning batch", start, start.AddHours(2), start, start.AddMinutes(15), rooms,
            students.Select(student => new ExamEnrollmentSelection(student.UserId, 10, "Extra time")).ToList(),
            lecturers.Select(lecturer => lecturer.UserId).ToList(), 1));
    }

    internal Task<HttpResponseMessage> Send(string suffix, AppUser user, object request)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/examschedules/bulk" + suffix);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId));
        message.Content = JsonContent.Create(request);
        return _client.SendAsync(message);
    }

    internal static JsonObject Creation(BulkExamScheduleRequest request, string hash)
    {
        var body = JsonSerializer.SerializeToNode(request, Json)!.AsObject();
        body["expectedPlanHash"] = hash;
        return body;
    }

    internal static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    internal async Task<string> Preview(Scenario scenario)
    {
        var plan = await Data(await Send("/preview", scenario.Examiner, scenario.Request));
        Assert.True(plan.GetProperty("isValid").GetBoolean(), plan.ToString());
        return plan.GetProperty("planHash").GetString()!;
    }

    [Fact]
    public async Task Preview_Then_Create_Persists_Exact_Seats_And_Chiefs_And_Retry_Does_Not_Duplicate()
    {
        var s = await Setup();
        var plan = await Data(await Send("/preview", s.Examiner, s.Request));
        Assert.True(plan.GetProperty("isValid").GetBoolean());
        Assert.Equal(2, plan.GetProperty("rooms").GetArrayLength());
        Assert.Equal(1, plan.GetProperty("unusedRoomIds").GetArrayLength());
        var reversed = s.Request with { RoomIds = s.Request.RoomIds.AsEnumerable().Reverse().ToList(),
            Students = s.Request.Students.AsEnumerable().Reverse().ToList(), LecturerIds = s.Request.LecturerIds.AsEnumerable().Reverse().ToList() };
        var repeat = await Data(await Send("/preview", s.Examiner, reversed));
        var hash = plan.GetProperty("planHash").GetString()!;
        Assert.Equal(hash, repeat.GetProperty("planHash").GetString());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.False(await db.ExamSchedules.AnyAsync(schedule => schedule.ExamSubjectId == s.Request.ExamSubjectId));
        }
        var createdResponse = await Send("", s.Examiner, Creation(s.Request, hash));
        Assert.True(createdResponse.StatusCode == HttpStatusCode.Created, await createdResponse.Content.ReadAsStringAsync());
        var created = await Data(createdResponse);
        var replay = await Data(await Send("", s.Examiner, Creation(reversed, hash)));
        Assert.Equal(created.GetProperty("createdAt").GetString(), replay.GetProperty("createdAt").GetString());
        Assert.Equal(created.GetProperty("schedules").ToString(), replay.GetProperty("schedules").ToString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send("", s.Examiner, Creation(s.Request with { Name = "Changed" }, hash))).StatusCode);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedules = await db.ExamSchedules.Where(schedule => schedule.ExamSubjectId == s.Request.ExamSubjectId).ToListAsync();
            Assert.Equal(2, schedules.Count);
            Assert.All(schedules, schedule => Assert.Equal(ExamScheduleStatus.Draft, schedule.Status));
            foreach (var room in plan.GetProperty("rooms").EnumerateArray())
            {
                var schedule = await db.ExamSchedules.Include(schedule => schedule.ExamShift).SingleAsync(schedule => schedule.ExamSubjectId == s.Request.ExamSubjectId && schedule.ExamShift.ExamRoomId == room.GetProperty("roomId").GetGuid());
                var sheets = await db.StudentExamSheets.Include(sheet => sheet.Enrollment).Where(sheet => sheet.Enrollment.ExamScheduleId == schedule.ExamScheduleId).ToListAsync();
                foreach (var student in room.GetProperty("students").EnumerateArray())
                {
                    var sheet = Assert.Single(sheets, sheet => sheet.Enrollment.StudentId == student.GetProperty("studentId").GetGuid());
                    Assert.Equal(student.GetProperty("seatId").GetGuid(), sheet.SeatId);
                    Assert.Equal(10, sheet.Enrollment.ExtraTimeMinutes);
                    Assert.Equal(ExamAttendanceStatus.NotCheckedIn, sheet.AttendanceStatus);
                }
                Assert.Equal(1, await db.InvigilatorAssignments.CountAsync(a => a.ExamScheduleId == schedule.ExamScheduleId && a.AssignmentRole == InvigilatorRole.Chief));
            }
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.EntityId == s.Request.RequestId && a.Action == "CreateExamSchedulesBulk"));
        }
        // Created schedules remain compatible with the existing validation/publish and seat-map queries.
        using var grading = new ExamGradingApiTests(_factory);
        foreach (var item in created.GetProperty("schedules").EnumerateArray())
        {
            var id = item.GetProperty("examScheduleId").GetGuid();
            Assert.Equal(HttpStatusCode.OK, (await grading.Send(HttpMethod.Get, $"/examschedules/{id}/seating", s.Examiner)).StatusCode);
            var validation = await ExamGradingApiTests.Data(await grading.Send(HttpMethod.Get, $"/examschedules/{id}/validation", s.Examiner));
            Assert.True(validation.GetProperty("isValid").GetBoolean(), validation.ToString());
            Assert.Equal(HttpStatusCode.OK, (await grading.Send(HttpMethod.Patch, $"/examschedules/{id}/publish", s.Examiner)).StatusCode);
        }
    }

    [Fact]
    public async Task Changed_Seats_Invalidate_Preview_And_Insufficient_Capacity_Creates_Nothing()
    {
        var s = await Setup();
        var hash = await Preview(s);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var seat = await db.RoomSeats.FirstAsync(seat => seat.ExamRoomId == s.Request.RoomIds[2]);
            seat.SeatCode = "New code";
            await db.SaveChangesAsync();
        }
        var stale = await Send("", s.Examiner, Creation(s.Request, hash));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("PLAN_CHANGED", await stale.Content.ReadAsStringAsync());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            foreach (var seat in await db.RoomSeats.Where(seat => s.Request.RoomIds.Contains(seat.ExamRoomId)).ToListAsync())
            {
                seat.HasComputer = false;
            }
            await db.SaveChangesAsync();
        }
        var invalid = await Data(await Send("/preview", s.Examiner, s.Request));
        Assert.False(invalid.GetProperty("isValid").GetBoolean());
        Assert.Contains(invalid.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "INSUFFICIENT_SEATS");
        Assert.Equal(HttpStatusCode.Conflict, (await Send("", s.Examiner, Creation(s.Request, hash))).StatusCode);
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await check.ExamSchedules.AnyAsync(schedule => schedule.ExamSubjectId == s.Request.ExamSubjectId));
    }

    [Fact]
    public async Task Missing_Profiles_Foreign_Resources_Roles_And_Malformed_Input_Are_Rejected()
    {
        var s = await Setup();
        foreach (var user in new[] { s.Students[0], s.Lecturers[0] })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Send("/preview", user, s.Request)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Send("/preview", s.Examiner, s.Request with { RoomIds = [Guid.NewGuid()] })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send("/preview", s.Examiner, s.Request with { LecturerIds = [s.Examiner.UserId] })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("/preview", s.Examiner, s.Request with { RoomIds = [s.Request.RoomIds[0], s.Request.RoomIds[0]] })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("/preview", s.Examiner, s.Request with { Students = [s.Request.Students[0], s.Request.Students[0]] })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("/preview", s.Examiner, s.Request with { EntryClosesAt = s.Request.EndsAt.AddMinutes(1) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("", s.Examiner, s.Request)).StatusCode);
        var invalid = Creation(s.Request, new string('a', 64));
        invalid.Remove("expectedPlanHash");
        invalid["students"] = new JsonArray((JsonNode?)null);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("/preview", s.Examiner, invalid)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var school = await db.Universities.FirstAsync(school => school.UniversityId != s.Examiner.UniversityId);
        var foreign = new ExamRoom { UniversityId = school.UniversityId, RoomCode = Guid.NewGuid().ToString("N")[..12], Name = "Foreign" };
        db.Add(foreign);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send("/preview", s.Examiner, s.Request with { RoomIds = [foreign.ExamRoomId] })).StatusCode);
    }

    [Fact]
    public async Task Camera_Extra_Time_Inactive_Users_And_Insufficient_Invigilators_Are_Reported()
    {
        var s = await Setup();
        var insufficient = await Data(await Send("/preview", s.Examiner, s.Request with { InvigilatorsPerRoom = 2 }));
        Assert.Contains(insufficient.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "INSUFFICIENT_INVIGILATORS");
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var exam = await db.ExamSubjects.SingleAsync(exam => exam.ExamSubjectId == s.Request.ExamSubjectId);
            exam.CameraRequired = true;
            exam.CameraUnavailablePolicy = CameraUnavailablePolicy.Block;
            foreach (var seat in await db.RoomSeats.Where(seat => s.Request.RoomIds.Contains(seat.ExamRoomId)).ToListAsync())
            {
                seat.HasCamera = false;
            }
            (await db.AppUsers.SingleAsync(user => user.UserId == s.Students[0].UserId)).Status = UserStatus.Inactive;
            await db.SaveChangesAsync();
        }
        var students = s.Request.Students.Select(student => student with { ExtraTimeMinutes = 100 }).ToList();
        var invalid = await Data(await Send("/preview", s.Examiner, s.Request with { Students = students }));
        foreach (var code in new[] { "INSUFFICIENT_SEATS", "STUDENT_INACTIVE", "DURATION_EXCEEDS_SHIFT" })
        {
            Assert.Contains(invalid.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == code);
        }
    }

    [Fact]
    public async Task Existing_Overlapping_Shift_And_People_Reservations_Are_Reported()
    {
        var s = await Setup();
        var hash = await Preview(s);
        await Data(await Send("", s.Examiner, Creation(s.Request, hash)));
        var conflict = await Data(await Send("/preview", s.Examiner, s.Request with { RequestId = Guid.NewGuid() }));
        foreach (var code in new[] { "ROOM_OVERLAP", "STUDENT_OVERLAP", "LECTURER_OVERLAP" })
        {
            Assert.Contains(conflict.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("code").GetString() == code);
        }
        Assert.Equal(HttpStatusCode.Conflict, (await Send("", s.Examiner, Creation(s.Request with { RequestId = Guid.NewGuid() }, hash))).StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
    }
}
