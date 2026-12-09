using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamSchedulingTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;
    private static int _dayOffset;

    public ExamSchedulingTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private sealed record Scenario(AppUser Examiner, AppUser Lecturer, AppUser Student,
        Guid ExamId, Guid RoomId, Guid ShiftId, Guid ScheduleId, DateTimeOffset Start);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser user, object? body = null)
    {
        var token = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60
        })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }

    private async Task<Scenario> SetupAsync(int seats = 2, bool camera = false)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Lecturer && x.Status == UserStatus.Active);
        var university = lecturer.UniversityId!.Value;
        var examiner = new AppUser
        {
            UniversityId = university, Role = UserRole.Examiner, Status = UserStatus.Active,
            Email = $"{Guid.NewGuid():N}@example.com", UserCode = Guid.NewGuid().ToString("N")[..15]
        };
        var student = await db.StudentProfiles.Include(x => x.AppUser).FirstAsync(x =>
            x.AppUser.UniversityId == university && x.AppUser.Status == UserStatus.Active && x.EnrollmentStatus == EnrollmentStatus.Studying);
        var subject = await db.Subjects.FirstAsync(x => x.UniversityId == university);
        var start = DateTimeOffset.UtcNow.AddDays(10 + Interlocked.Increment(ref _dayOffset));
        var semester = new Semester
        {
            UniversityId = university, SemesterCode = Guid.NewGuid().ToString("N")[..15],
            StartDate = DateOnly.FromDateTime(start.AddDays(-1).DateTime), EndDate = DateOnly.FromDateTime(start.AddDays(2).DateTime)
        };
        var type = new ExamType { UniversityId = university, Code = Guid.NewGuid().ToString("N"), Name = "Scheduling" };
        var exam = new ExamSubject
        {
            SubjectId = subject.SubjectId, SemesterId = semester.SemesterId, ExamTypeId = type.ExamTypeId,
            CreatedBy = examiner.UserId, Name = "Scheduled exam", DurationMinutes = 60,
            Status = ExamSubjectStatus.Ready, CameraRequired = camera
        };
        db.AddRange(examiner, semester, type, exam,
            new ExamPaper { ExamSubjectId = exam.ExamSubjectId, Status = ExamPaperStatus.Published, PaperCode = "A", PublishedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var roomResponse = await SendAsync(HttpMethod.Post, "/examrooms", examiner,
            new { universityId = university, roomCode = Guid.NewGuid().ToString("N"), name = "Room" });
        var roomId = (await DataAsync(roomResponse)).GetProperty("examRoomId").GetGuid();
        for (var index = 1; index <= seats; index++)
        {
            await DataAsync(await SendAsync(HttpMethod.Post, $"/examrooms/{roomId}/seats", examiner,
                new { seatCode = $"A{index}", rowNumber = 1, columnNumber = index, isAvailable = true, hasComputer = true, hasCamera = false }));
        }
        var shiftId = (await DataAsync(await SendAsync(HttpMethod.Post, "/examshifts", examiner,
            new { examRoomId = roomId, name = "Morning", startsAt = start, endsAt = start.AddHours(2) })))
            .GetProperty("examShiftId").GetGuid();
        var scheduleId = (await DataAsync(await SendAsync(HttpMethod.Post, "/examschedules", examiner,
            new { examSubjectId = exam.ExamSubjectId, examShiftId = shiftId, entryOpensAt = start, entryClosesAt = start.AddMinutes(10) })))
            .GetProperty("examScheduleId").GetGuid();
        return new Scenario(examiner, lecturer, student.AppUser, exam.ExamSubjectId, roomId, shiftId, scheduleId, start);
    }

    private Task<HttpResponseMessage> EnrollAsync(Scenario scenario, int extra = 0) =>
        SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/enrollments", scenario.Examiner,
            new { students = new[] { new { studentId = scenario.Student.UserId, extraTimeMinutes = extra } } });

    [Fact]
    public async Task FullFlow_ManualScheduling_AutoSeats_Publish_AndPersonalVisibility()
    {
        var scenario = await SetupAsync();
        var hidden = await DataAsync(await SendAsync(HttpMethod.Get, "/me/exam-schedules", scenario.Student));
        Assert.DoesNotContain(hidden.GetProperty("items").EnumerateArray(), x => x.GetProperty("schedule").GetProperty("examScheduleId").GetGuid() == scenario.ScheduleId);
        await DataAsync(await EnrollAsync(scenario));
        await DataAsync(await SendAsync(HttpMethod.Put, $"/examschedules/{scenario.ScheduleId}/invigilators", scenario.Examiner,
            new { invigilators = new[] { new { lecturerId = scenario.Lecturer.UserId, assignmentRole = "Chief" } } }));
        var seats = await DataAsync(await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/seating/auto-assign", scenario.Examiner));
        Assert.Equal("A1", seats[0].GetProperty("seatCode").GetString());
        var again = await DataAsync(await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/seating/auto-assign", scenario.Examiner));
        Assert.Equal(seats[0].GetProperty("studentExamSheetId").GetGuid(), again[0].GetProperty("studentExamSheetId").GetGuid());
        var validation = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/validation", scenario.Examiner));
        Assert.True(validation.GetProperty("isValid").GetBoolean());
        await DataAsync(await SendAsync(HttpMethod.Patch, $"/examschedules/{scenario.ScheduleId}/publish", scenario.Examiner));
        var mine = await DataAsync(await SendAsync(HttpMethod.Get, "/me/exam-schedules?pageSize=100", scenario.Student));
        var ownSchedule = Assert.Single(mine.GetProperty("items").EnumerateArray(), x => x.GetProperty("schedule").GetProperty("examScheduleId").GetGuid() == scenario.ScheduleId);
        Assert.Equal("A1", ownSchedule.GetProperty("seatCode").GetString());
        Assert.DoesNotContain("questionSnapshot", mine.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var edit = await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/seating/auto-assign", scenario.Examiner);
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
    }

    [Fact]
    public async Task DuplicateEnrollment_AndExcessExtraTime_AreRejected()
    {
        var scenario = await SetupAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await EnrollAsync(scenario, 51)).StatusCode);
        await DataAsync(await EnrollAsync(scenario, 50));
        Assert.Equal(HttpStatusCode.Conflict, (await EnrollAsync(scenario)).StatusCode);
        var list = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/enrollments", scenario.Examiner));
        Assert.Single(list.EnumerateArray());
    }

    [Fact]
    public async Task InsufficientEquipment_DoesNotWriteAnySheets()
    {
        var scenario = await SetupAsync(camera: true);
        await DataAsync(await EnrollAsync(scenario));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/seating/auto-assign", scenario.Examiner)).StatusCode);
        var sheets = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/seating", scenario.Examiner));
        Assert.Empty(sheets.EnumerateArray());
    }

    [Fact]
    public async Task OverlappingRoomShiftRejected_ButAdjacentShiftAllowed()
    {
        var scenario = await SetupAsync();
        var overlapping = await SendAsync(HttpMethod.Post, "/examshifts", scenario.Examiner,
            new { examRoomId = scenario.RoomId, name = "Overlap", startsAt = scenario.Start.AddHours(1), endsAt = scenario.Start.AddHours(3) });
        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        await DataAsync(await SendAsync(HttpMethod.Post, "/examshifts", scenario.Examiner,
            new { examRoomId = scenario.RoomId, name = "Next", startsAt = scenario.Start.AddHours(2), endsAt = scenario.Start.AddHours(4) }));
    }

    [Fact]
    public async Task CancellationReleasesStudentAndInvigilator_AndPreservesSheetHistory()
    {
        var scenario = await SetupAsync();
        await DataAsync(await EnrollAsync(scenario));
        await DataAsync(await SendAsync(HttpMethod.Put, $"/examschedules/{scenario.ScheduleId}/invigilators", scenario.Examiner,
            new { invigilators = new[] { new { lecturerId = scenario.Lecturer.UserId, assignmentRole = "Chief" } } }));
        await DataAsync(await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/seating/auto-assign", scenario.Examiner));
        await DataAsync(await SendAsync(HttpMethod.Patch, $"/examschedules/{scenario.ScheduleId}/cancel", scenario.Examiner));
        var check = await DataAsync(await SendAsync(HttpMethod.Post, "/examschedules/check-conflicts", scenario.Examiner,
            new { examShiftId = scenario.ShiftId, studentIds = new[] { scenario.Student.UserId }, lecturerIds = new[] { scenario.Lecturer.UserId } }));
        Assert.Empty(check.EnumerateArray());
        var sheets = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/seating", scenario.Examiner));
        Assert.Single(sheets.EnumerateArray());
    }

    [Fact]
    public async Task StudentsCannotManageSchedules_AndForeignUniversityCannotReadThem()
    {
        var scenario = await SetupAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, "/examschedules", scenario.Student)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var university = await db.Universities.FirstAsync(x => x.UniversityId != scenario.Examiner.UniversityId);
        var foreign = new AppUser { UniversityId = university.UniversityId, Role = UserRole.Examiner, UserCode = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(foreign);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}", foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/examrooms/{scenario.RoomId}/seats", foreign)).StatusCode);
    }
    private async Task<Guid> OtherScheduleAsync(Scenario scenario)
    {
        var roomId = (await DataAsync(await SendAsync(HttpMethod.Post, "/examrooms", scenario.Examiner,
            new { universityId = scenario.Examiner.UniversityId, roomCode = Guid.NewGuid().ToString("N"), name = "Other room" })))
            .GetProperty("examRoomId").GetGuid();
        var shiftId = (await DataAsync(await SendAsync(HttpMethod.Post, "/examshifts", scenario.Examiner,
            new { examRoomId = roomId, name = "Same time", startsAt = scenario.Start, endsAt = scenario.Start.AddHours(2) })))
            .GetProperty("examShiftId").GetGuid();
        return (await DataAsync(await SendAsync(HttpMethod.Post, "/examschedules", scenario.Examiner,
            new { examSubjectId = scenario.ExamId, examShiftId = shiftId, entryOpensAt = scenario.Start, entryClosesAt = scenario.Start.AddMinutes(10) })))
            .GetProperty("examScheduleId").GetGuid();
    }

    [Fact]
    public async Task StudentAndInvigilatorCannotBeAssignedToOverlappingRooms()
    {
        var scenario = await SetupAsync();
        var other = await OtherScheduleAsync(scenario);
        await DataAsync(await EnrollAsync(scenario));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post, $"/examschedules/{other}/enrollments", scenario.Examiner,
            new { students = new[] { new { studentId = scenario.Student.UserId } } })).StatusCode);
        var body = new { invigilators = new[] { new { lecturerId = scenario.Lecturer.UserId, assignmentRole = "Chief" } } };
        await DataAsync(await SendAsync(HttpMethod.Put, $"/examschedules/{scenario.ScheduleId}/invigilators", scenario.Examiner, body));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, $"/examschedules/{other}/invigilators", scenario.Examiner, body)).StatusCode);
        var check = await DataAsync(await SendAsync(HttpMethod.Post, "/examschedules/check-conflicts", scenario.Examiner,
            new { examShiftId = scenario.ShiftId, excludeScheduleId = other,
                studentIds = new[] { scenario.Student.UserId }, lecturerIds = new[] { scenario.Lecturer.UserId } }));
        Assert.Contains(check.EnumerateArray(), x => x.GetProperty("type").GetString() == "Student");
        Assert.Contains(check.EnumerateArray(), x => x.GetProperty("type").GetString() == "Lecturer");
    }

    [Fact]
    public async Task MissingSeatsOrChiefPreventsPublication_AndCancellationAllowsShiftCancellation()
    {
        var scenario = await SetupAsync(seats: 0);
        await DataAsync(await EnrollAsync(scenario));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Patch, $"/examschedules/{scenario.ScheduleId}/publish", scenario.Examiner)).StatusCode);
        await DataAsync(await SendAsync(HttpMethod.Patch, $"/examschedules/{scenario.ScheduleId}/cancel", scenario.Examiner));
        await DataAsync(await SendAsync(HttpMethod.Patch, $"/examshifts/{scenario.ShiftId}/cancel", scenario.Examiner));
    }

    [Fact]
    public async Task NullAndDuplicateBatchInputsAreRejectedWithoutWritingEnrollments()
    {
        var scenario = await SetupAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/enrollments", scenario.Examiner,
            new { students = new object?[] { null } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/enrollments", scenario.Examiner,
            new { students = new[] { new { studentId = scenario.Student.UserId }, new { studentId = scenario.Student.UserId } } })).StatusCode);
        var enrollments = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/enrollments", scenario.Examiner));
        Assert.Empty(enrollments.EnumerateArray());
    }

    [Fact]
    public async Task ScheduledQuestionCannotBeArchived()
    {
        var scenario = await SetupAsync();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var exam = await db.ExamSubjects.FindAsync(scenario.ExamId);
        var topic = await db.Topics.FirstAsync(x => x.SubjectId == exam!.SubjectId);
        var paper = await db.ExamPapers.FirstAsync(x => x.ExamSubjectId == scenario.ExamId);
        var question = new Question { TopicId = topic.TopicId, CreatedBy = scenario.Lecturer.UserId,
            Content = "Scheduled question", QuestionType = QuestionType.Essay, Status = QuestionStatus.Active ,ExamTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId};
        db.Add(question);
        db.Add(new ExamQuestion { ExamPaperId = paper.ExamPaperId, QuestionId = question.QuestionId,
            DisplayOrder = 1, MaxScore = 1, QuestionSnapshot = "{}" });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Patch,
            $"/questions/{question.QuestionId}/archive", scenario.Lecturer)).StatusCode);
    }

    [Theory]
    [InlineData(CameraUnavailablePolicy.AllowWithFlag)]
    [InlineData(CameraUnavailablePolicy.Allow)]
    public async Task NonBlockingCameraPolicyAllowsSeatsWithoutCameraAndPublication(CameraUnavailablePolicy policy)
    {
        var scenario = await SetupAsync(camera: true);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            (await db.ExamSubjects.FindAsync(scenario.ExamId))!.CameraUnavailablePolicy = policy;
            await db.SaveChangesAsync();
        }
        await DataAsync(await EnrollAsync(scenario));
        await DataAsync(await SendAsync(HttpMethod.Put, $"/examschedules/{scenario.ScheduleId}/invigilators", scenario.Examiner,
            new { invigilators = new[] { new { lecturerId = scenario.Lecturer.UserId, assignmentRole = "Chief" } } }));
        await DataAsync(await SendAsync(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/seating/auto-assign", scenario.Examiner));
        var validation = await DataAsync(await SendAsync(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/validation", scenario.Examiner));
        Assert.True(validation.GetProperty("isValid").GetBoolean());
        await DataAsync(await SendAsync(HttpMethod.Patch, $"/examschedules/{scenario.ScheduleId}/publish", scenario.Examiner));
    }

}
