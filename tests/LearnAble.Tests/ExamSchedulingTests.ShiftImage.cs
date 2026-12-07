using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamSchedulingTests
{
    private async Task<string> AddStudentShiftImageAsync(Scenario scenario, ExamScheduleStatus status = ExamScheduleStatus.Published)
    {
        await DataAsync(await EnrollAsync(scenario));
        var key = $"imgs/exam-shifts/{scenario.ShiftId}/test.png";
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var schedule = await db.ExamSchedules.SingleAsync(s => s.ExamScheduleId == scenario.ScheduleId);
        schedule.Status = status;
        db.Add(new ExamShiftImage { ExamShiftId = scenario.ShiftId, Bucket = "test-images", ObjectKey = key });
        await db.SaveChangesAsync();
        _factory.Storage.Objects[key] = new byte[] { 1, 2, 3 };
        return key;
    }

    [Theory]
    [InlineData(ExamScheduleStatus.Published)]
    [InlineData(ExamScheduleStatus.Open)]
    [InlineData(ExamScheduleStatus.Closed)]
    public async Task StudentGetsOnlyOwnShiftImageAsJsonWithTenMinuteExpiryAndNoStore(ExamScheduleStatus status)
    {
        var scenario = await SetupAsync();
        await AddStudentShiftImageAsync(scenario, status);
        var before = DateTimeOffset.UtcNow;
        using var response = await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/shift-image", scenario.Student);
        var image = await DataAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.StartsWith("https://storage.example/", image.GetProperty("url").GetString());
        Assert.InRange(image.GetProperty("expiresAt").GetDateTimeOffset(), before.AddMinutes(10), DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Equal(2, image.EnumerateObject().Count());
        var schedules = await DataAsync(await SendAsync(HttpMethod.Get, $"/me/exam-schedules?roomId={scenario.RoomId}&pageSize=100", scenario.Student));
        var own = Assert.Single(schedules.GetProperty("items").EnumerateArray(), item => item.GetProperty("schedule").GetProperty("examScheduleId").GetGuid() == scenario.ScheduleId);
        Assert.True(own.GetProperty("hasShiftImage").GetBoolean());
    }

    [Fact]
    public async Task ShiftImageEnforcesStudentRoleEnrollmentAndUniversity()
    {
        var scenario = await SetupAsync();
        await AddStudentShiftImageAsync(scenario);
        var path = $"/me/exam-schedules/{scenario.ScheduleId}/shift-image";
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1" + path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, path, scenario.Examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, path, scenario.Lecturer)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var other = new AppUser
        {
            UniversityId = scenario.Student.UniversityId,
            Role = UserRole.Student,
            FullName = "Other Student",
            Email = $"{Guid.NewGuid():N}@example.invalid",
            UserCode = Guid.NewGuid().ToString("N")[..20]
        };
        db.Add(other); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, other)).StatusCode);
        other.UniversityId = (await db.Universities.FirstAsync(u => u.UniversityId != scenario.Student.UniversityId)).UniversityId;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, other)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{Guid.NewGuid()}/shift-image", scenario.Student)).StatusCode);
        var enrollment = await db.ExamEnrollments.SingleAsync(e => e.ExamScheduleId == scenario.ScheduleId && e.StudentId == scenario.Student.UserId);
        enrollment.Status = ExamEnrollmentStatus.Cancelled; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, scenario.Student)).StatusCode);
    }

    [Theory]
    [InlineData(ExamScheduleStatus.Draft)]
    [InlineData(ExamScheduleStatus.Cancelled)]
    public async Task DraftAndCancelledSchedulesDoNotExposeShiftImages(ExamScheduleStatus status)
    {
        var scenario = await SetupAsync(); await AddStudentShiftImageAsync(scenario, status);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/me/exam-schedules/{scenario.ScheduleId}/shift-image", scenario.Student)).StatusCode);
    }

    [Fact]
    public async Task MissingImageMetadataOrS3ObjectReturnsNotFoundAndListFlagReflectsMetadata()
    {
        var scenario = await SetupAsync(); await DataAsync(await EnrollAsync(scenario));
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.SingleAsync(s => s.ExamScheduleId == scenario.ScheduleId);
            schedule.Status = ExamScheduleStatus.Published; await db.SaveChangesAsync();
        }
        var path = $"/me/exam-schedules/{scenario.ScheduleId}/shift-image";
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, scenario.Student)).StatusCode);
        var schedules = await DataAsync(await SendAsync(HttpMethod.Get, $"/me/exam-schedules?roomId={scenario.RoomId}&pageSize=100", scenario.Student));
        Assert.False(Assert.Single(schedules.GetProperty("items").EnumerateArray()).GetProperty("hasShiftImage").GetBoolean());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            db.Add(new ExamShiftImage { ExamShiftId = scenario.ShiftId, Bucket = "test-images", ObjectKey = "missing.png" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, scenario.Student)).StatusCode);
    }
}
