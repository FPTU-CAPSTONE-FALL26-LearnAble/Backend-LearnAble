using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamRoomOperationTests
{
    [Fact]
    public async Task Chief_Closes_After_End_And_Retry_Preserves_Closing_And_Audit()
    {
        var s = await SetupAsync(ExamScheduleStatus.Open);
        var path = $"/lecturer/exam-schedules/{s.ScheduleId}/close";
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post, path, s.Chief)).StatusCode);
        _clock.Now = s.Start.AddHours(2);
        foreach (var actor in new[] { s.Assistant, s.Outsider, s.Examiner, s.Student })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Post, path, actor)).StatusCode);
        var result = await DataAsync(await SendAsync(HttpMethod.Post, path, s.Chief));
        Assert.Equal("Closed", result.GetProperty("status").GetString());
        var repeat = await DataAsync(await SendAsync(HttpMethod.Post, path, s.Chief));
        Assert.Equal(result.GetProperty("closedAt").GetString(), repeat.GetProperty("closedAt").GetString());
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == "CloseExamRoom" && a.EntityId == s.ScheduleId);
        Assert.Equal("ExamSchedule", audit.EntityType);
        Assert.Equal(s.Chief.UserId, audit.ActorId);
        var waiting = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(s), s.Student));
        Assert.False(waiting.GetProperty("canStartExam").GetBoolean());
    }

    [Fact]
    public async Task Active_Attempts_Even_Expired_Block_Close_Until_Finalized()
    {
        var s = await SetupAsync(ExamScheduleStatus.Open);
        _clock.Now = s.Start.AddHours(2);
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var attempt = new ExamAttempt { EnrollmentId = s.EnrollmentId, ExamPaperId = s.PaperId, PaperVersion = 1,
            StartedAt = s.Start, DeadlineAt = s.Start.AddHours(1), ShiftEndsAt = s.Start.AddHours(2), DurationMinutes = 60 };
        db.Add(attempt);
        await db.SaveChangesAsync();
        var path = $"/lecturer/exam-schedules/{s.ScheduleId}/close";
        var blocked = await SendAsync(HttpMethod.Post, path, s.Chief);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("ACTIVE_ATTEMPTS_REMAIN", await blocked.Content.ReadAsStringAsync());
        attempt.Status = ExamAttemptStatus.Submitted;
        await db.SaveChangesAsync();
        await DataAsync(await SendAsync(HttpMethod.Post, path, s.Chief));
        Assert.Equal(ExamAttemptStatus.Submitted, (await db.ExamAttempts.SingleAsync(a => a.AttemptId == attempt.AttemptId)).Status);
    }

    [Fact]
    public async Task Published_Room_Cannot_Be_Closed_Without_Opening()
    {
        var s = await SetupAsync();
        _clock.Now = s.Start.AddHours(2);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post,
            $"/lecturer/exam-schedules/{s.ScheduleId}/close", s.Chief)).StatusCode);
    }
    internal async Task VerifyCloseRollbackAsync(PostgresNotificationTests.FailureAfterFlush failure)
    {
        var scenario = await SetupAsync(ExamScheduleStatus.Open);
        _clock.Now = scenario.Start.AddHours(2);
        var path = $"/lecturer/exam-schedules/{scenario.ScheduleId}/close";
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SendAsync(HttpMethod.Post, path, scenario.Chief)).StatusCode);
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.SingleAsync(schedule => schedule.ExamScheduleId == scenario.ScheduleId);
            Assert.Equal(ExamScheduleStatus.Open, schedule.Status);
            Assert.Null(schedule.ClosedAt);
            Assert.False(await db.AuditLogs.AnyAsync(audit => audit.EntityId == scenario.ScheduleId && audit.Action == "CloseExamRoom"));
        }
        await DataAsync(await SendAsync(HttpMethod.Post, path, scenario.Chief));
    }
}
