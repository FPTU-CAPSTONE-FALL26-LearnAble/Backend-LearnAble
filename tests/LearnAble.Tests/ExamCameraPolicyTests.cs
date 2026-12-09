using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class ExamCameraPolicyTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;
    private sealed record Scenario(
    AppUser Owner,
    Guid ExamId,
    Guid SubjectId,
    Guid TypeId,
    Guid SemesterId
);
    public ExamCameraPolicyTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        AppUser user,
        object? body = null,
        string? etag = null
    )
    {
        var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }

        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private async Task<Scenario> SetupAsync(bool required = false, CameraUnavailablePolicy policy = CameraUnavailablePolicy.Block)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var subject = await db.Subjects.FirstAsync();
        var user = new AppUser
        {
            UniversityId = subject.UniversityId,
            Role = UserRole.Lecturer,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"};
        var type = new ExamType { UniversityId = subject.UniversityId,
            Code = Guid.NewGuid().ToString("N"),
            Name = "Camera policy"
        };
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == subject.UniversityId);
        db.AddRange(user, type);
        await db.SaveChangesAsync();
        var response = await SendAsync(HttpMethod.Post, "/examsubjects", user, new ExamSubjectRequestModel(subject.SubjectId, type.ExamTypeId, semester.SemesterId, "Camera exam", CameraRequired: required, CameraUnavailablePolicy: LearnAble.BE.Services.Mappings.EnumMapping.ToContract(policy)));
        var result = await DataAsync(response);
        var examId = result.GetProperty("examSubjectId").GetGuid();
        var legacy = (await db.ExamSubjects.FindAsync(examId))!;
        legacy.Purpose = "Legacy"; legacy.RequiresSealing = false;
        await db.SaveChangesAsync();
        return new Scenario(user, examId, subject.SubjectId, type.ExamTypeId, semester.SemesterId);
    }

    [Theory]
    [InlineData(CameraUnavailablePolicy.Block)]
    [InlineData(CameraUnavailablePolicy.AllowWithFlag)]
    [InlineData(CameraUnavailablePolicy.Allow)]
    public async Task CreationStoresRequestedCameraSettings(CameraUnavailablePolicy policy)
    {
        var scenario = await SetupAsync(true, policy);
        var result = await DataAsync(await SendAsync(HttpMethod.Get, $"/examsubjects/{scenario.ExamId}/camera-policy", scenario.Owner));
        Assert.True(result.GetProperty("cameraRequired").GetBoolean());
        Assert.Equal(policy.ToString(), result.GetProperty("cameraUnavailablePolicy").GetString());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var exam = await db.ExamSubjects.FindAsync(scenario.ExamId);
        Assert.Equal(policy, exam!.CameraUnavailablePolicy);
        Assert.True(exam.CameraRequired);
    }

    [Fact]
    public async Task CameraEndpointUpdatesReadyExamWithoutChangingOtherSettings()
    {
        var scenario = await SetupAsync();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var exam = (await db.ExamSubjects.FindAsync(scenario.ExamId))!;
            exam.Status = ExamSubjectStatus.Ready;
            db.Add(new ExamPaper { ExamSubjectId = scenario.ExamId, PaperCode = "A", Status = ExamPaperStatus.Published, PublishedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        var get = await SendAsync(HttpMethod.Get, $"/examsubjects/{scenario.ExamId}/camera-policy", scenario.Owner);
        await DataAsync(get);
        var updated = await DataAsync(await SendAsync(HttpMethod.Put, $"/examsubjects/{scenario.ExamId}/camera-policy", scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = "AllowWithFlag" }, get.Headers.ETag!.ToString()));
        Assert.Equal("AllowWithFlag", updated.GetProperty("cameraUnavailablePolicy").GetString());
        await using var verification = new LearnAbleDbContext(_factory.DatabaseOptions);
        var saved = (await verification.ExamSubjects.FindAsync(scenario.ExamId))!;
        Assert.Equal("Camera exam", saved.Name);
        Assert.Equal(60, saved.DurationMinutes);
        Assert.Equal(ExamSubjectStatus.Ready, saved.Status);
        Assert.True(await verification.AuditLogs.AnyAsync(x => x.EntityId == scenario.ExamId && x.Action == "UpdateCameraPolicy"));
    }

    [Fact]
    public async Task FullUpdateAlsoStoresCameraSettingsAndAllowsDisabling()
    {
        var scenario = await SetupAsync(true, CameraUnavailablePolicy.AllowWithFlag);
        var get = await SendAsync(HttpMethod.Get, $"/examsubjects/{scenario.ExamId}", scenario.Owner);
        await DataAsync(get);
        var updated = await DataAsync(await SendAsync(HttpMethod.Put, $"/examsubjects/{scenario.ExamId}", scenario.Owner, new ExamSubjectRequestModel(scenario.SubjectId, scenario.TypeId, scenario.SemesterId, "Edited", CameraRequired: false, CameraUnavailablePolicy: LearnAble.BE.Services.Enums.CameraUnavailablePolicy.Allow), get.Headers.ETag!.ToString()));
        Assert.False(updated.GetProperty("cameraRequired").GetBoolean());
        Assert.Equal("Allow", updated.GetProperty("cameraUnavailablePolicy").GetString());
    }

    [Fact]
    public async Task DedicatedUpdateRequiresBothFieldsValidPolicyAndCorrectEtag()
    {
        var scenario = await SetupAsync();
        var path = $"/examsubjects/{scenario.ExamId}/camera-policy";
        var get = await SendAsync(HttpMethod.Get, path, scenario.Owner);
        await DataAsync(get);
        var tag = get.Headers.ETag!.ToString();
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = "Block" })).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = "Block" }, $"\"{scenario.ExamId:N}-999\"")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true }, tag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = 999 }, tag)).StatusCode);
    }

    [Fact]
    public async Task NonOwnerLecturerStudentAndForeignExaminerCannotConfigureCamera()
    {
        var scenario = await SetupAsync();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var path = $"/examsubjects/{scenario.ExamId}/camera-policy";
        foreach (var role in new[]
        {
            UserRole.Lecturer,
            UserRole.Student
        }

        )
        {
            var user = await db.AppUsers.FirstAsync(x => x.Role == role && x.Status == UserStatus.Active);
            Assert.Equal(role == UserRole.Lecturer ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, path, user)).StatusCode);
        }

        var foreignUniversity = await db.Universities.FirstAsync(x => x.UniversityId != scenario.Owner.UniversityId);
        var foreign = new AppUser
        {
            UniversityId = foreignUniversity.UniversityId,
            Role = UserRole.Examiner,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"};
        db.Add(foreign);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, foreign)).StatusCode);
    }

    [Theory]
    [InlineData(false, CameraUnavailablePolicy.Block, false, true, false)]
    [InlineData(false, CameraUnavailablePolicy.AllowWithFlag, false, true, false)]
    [InlineData(true, CameraUnavailablePolicy.Block, true, true, false)]
    [InlineData(true, CameraUnavailablePolicy.Block, false, false, false)]
    [InlineData(true, CameraUnavailablePolicy.AllowWithFlag, true, true, false)]
    [InlineData(true, CameraUnavailablePolicy.AllowWithFlag, false, true, true)]
    [InlineData(true, CameraUnavailablePolicy.Allow, false, true, false)]
    public void EvaluationDistinguishesBlockingFlaggingAndNormalEntry(
        bool required,
        CameraUnavailablePolicy policy,
        bool available,
        bool allowed,
        bool flagged
    )
    {
        var result = ExamCameraPolicy.Evaluate(required, policy, available);
        Assert.Equal(allowed, result.CanStartExam);
        Assert.Equal(flagged, result.ShouldFlag);
    }

    [Fact]
    public void InvalidPolicyCannotSilentlyAllowEntry()
    {
        Assert.Throws<InvalidRequestException>(() => ExamCameraPolicy.Evaluate(false, (CameraUnavailablePolicy)999, true));
    }

    [Theory]
    [InlineData(ExamScheduleStatus.Published, false)]
    [InlineData(ExamScheduleStatus.Open, true)]
    [InlineData(ExamScheduleStatus.Cancelled, false)]
    public async Task CameraCannotChangeOnceAnActiveShiftStartsOrRoomOpens(ExamScheduleStatus status, bool opened)
    {
        var scenario = await SetupAsync();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var room = new ExamRoom
            {
                UniversityId = scenario.Owner.UniversityId!.Value,
                RoomCode = Guid.NewGuid().ToString("N"),
                Name = "Camera room"
            };
            var shift = new ExamShift
            {
                ExamRoomId = room.ExamRoomId,
                StartsAt = DateTimeOffset.UtcNow.AddMinutes(-5),
                EndsAt = DateTimeOffset.UtcNow.AddHours(2)
            };
            var schedule = new ExamSchedule
            {
                ExamSubjectId = scenario.ExamId,
                ExamShiftId = shift.ExamShiftId,
                EntryOpensAt = shift.StartsAt,
                EntryClosesAt = shift.StartsAt.AddHours(1),
                Status = status,
                OpenedAt = opened ? DateTimeOffset.UtcNow : null,
                OpenedBy = opened ? scenario.Owner.UserId : null
            };
            db.AddRange(room, shift, schedule);
            await db.SaveChangesAsync();
        }

        var path = $"/examsubjects/{scenario.ExamId}/camera-policy";
        var get = await SendAsync(HttpMethod.Get, path, scenario.Owner);
        await DataAsync(get);
        var result = await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = "AllowWithFlag" }, get.Headers.ETag!.ToString());
        Assert.Equal(status == ExamScheduleStatus.Cancelled ? HttpStatusCode.OK : HttpStatusCode.Conflict, result.StatusCode);
    }

    [Fact]
    public async Task EnablingBlockingPolicyRejectsExistingSeatWithoutCamera()
    {
        var scenario = await SetupAsync();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var student = await db.StudentProfiles.Include(x => x.AppUser).FirstAsync(x => x.AppUser.UniversityId == scenario.Owner.UniversityId);
            var room = new ExamRoom
            {
                UniversityId = scenario.Owner.UniversityId!.Value,
                RoomCode = Guid.NewGuid().ToString("N"),
                Name = "No camera"
            };
            var shift = new ExamShift
            {
                ExamRoomId = room.ExamRoomId,
                StartsAt = DateTimeOffset.UtcNow.AddDays(1),
                EndsAt = DateTimeOffset.UtcNow.AddDays(1).AddHours(2)
            };
            var schedule = new ExamSchedule
            {
                ExamSubjectId = scenario.ExamId,
                ExamShiftId = shift.ExamShiftId,
                EntryOpensAt = shift.StartsAt,
                EntryClosesAt = shift.StartsAt.AddMinutes(10),
                Status = ExamScheduleStatus.Published
            };
            var enrollment = new ExamEnrollment
            {
                ExamScheduleId = schedule.ExamScheduleId,
                StudentId = student.UserId
            };
            var seat = new RoomSeat
            {
                ExamRoomId = room.ExamRoomId,
                SeatCode = "A1",
                RowNumber = 1,
                ColumnNumber = 1,
                HasComputer = true,
                HasCamera = false
            };
            db.AddRange(room, shift, schedule, enrollment, seat, new StudentExamSheet { EnrollmentId = enrollment.EnrollmentId, SeatId = seat.SeatId });
            await db.SaveChangesAsync();
        }

        var path = $"/examsubjects/{scenario.ExamId}/camera-policy";
        var get = await SendAsync(HttpMethod.Get, path, scenario.Owner);
        await DataAsync(get);
        var tag = get.Headers.ETag!.ToString();
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = "Block" }, tag)).StatusCode);
        var allowed = await DataAsync(await SendAsync(HttpMethod.Put, path, scenario.Owner, new { cameraRequired = true, cameraUnavailablePolicy = "AllowWithFlag" }, tag));
        Assert.Equal("AllowWithFlag", allowed.GetProperty("cameraUnavailablePolicy").GetString());
    }
}
