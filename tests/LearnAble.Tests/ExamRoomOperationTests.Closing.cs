using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamRoomOperationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Chief_Closes_And_Retry_Preserves_Closing_And_Audit(bool beforeEnd)
    {
        var s = await SetupAsync(ExamScheduleStatus.Open);
        var path = $"/lecturer/exam-schedules/{s.ScheduleId}/close";
        if (!beforeEnd) { _clock.Now = s.Start.AddHours(2); }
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
        var schedule = await db.ExamSchedules.Include(x => x.ExamShift).SingleAsync(x => x.ExamScheduleId == s.ScheduleId);
        Assert.Equal(s.Start.AddHours(2), schedule.ExamShift.EndsAt);
        var waiting = await DataAsync(await SendAsync(HttpMethod.Get, EntryPath(s), s.Student));
        Assert.False(waiting.GetProperty("canStartExam").GetBoolean());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Active_Attempts_Even_Expired_Block_Close_Until_Finalized(bool beforeEnd)
    {
        var s = await SetupAsync(ExamScheduleStatus.Open);
        _clock.Now = beforeEnd ? s.Start.AddMinutes(90) : s.Start.AddHours(2);
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var attempt = new ExamAttempt { EnrollmentId = s.EnrollmentId, ExamPaperId = s.PaperId, PaperVersion = 1,
            StartedAt = s.Start, DeadlineAt = s.Start.AddHours(1), ShiftEndsAt = s.Start.AddHours(2), DurationMinutes = 60 };
        db.Add(attempt);
        (await db.ExamSchedules.FindAsync(s.ScheduleId))!.AttendancePolicyVersion = 1;
        await db.SaveChangesAsync();
        var path = $"/lecturer/exam-schedules/{s.ScheduleId}/close";
        var blocked = await SendAsync(HttpMethod.Post, path, s.Chief);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("ACTIVE_ATTEMPTS_REMAIN", await blocked.Content.ReadAsStringAsync());
        await using (var blockedState = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await blockedState.ExamSchedules.FindAsync(s.ScheduleId);
            Assert.Equal(ExamScheduleStatus.Open, schedule!.Status);
            Assert.Null(schedule.AttendanceFinalizedAt);
        }
        attempt.Status = ExamAttemptStatus.Submitted;
        await db.SaveChangesAsync();
        await DataAsync(await SendAsync(HttpMethod.Post, path, s.Chief));
        Assert.Equal(ExamAttemptStatus.Submitted, (await db.ExamAttempts.SingleAsync(a => a.AttemptId == attempt.AttemptId)).Status);
    }

    [Fact]
    public async Task EarlyCloseFinalizesAttendanceAtClosedAtAndWorkerRetriesPendingRooms()
    {
        var s = await SetupAsync(ExamScheduleStatus.Open);
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            (await db.ExamSchedules.FindAsync(s.ScheduleId))!.AttendancePolicyVersion = 1;
            await db.SaveChangesAsync();
        }
        await DataAsync(await SendAsync(HttpMethod.Post, $"/lecturer/exam-schedules/{s.ScheduleId}/close", s.Chief));
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.FindAsync(s.ScheduleId);
            Assert.NotNull(schedule!.AttendanceFinalizedAt);
            var sheets = await db.StudentExamSheets.Where(x => x.Enrollment.ExamScheduleId == s.ScheduleId).ToListAsync();
            Assert.All(sheets, sheet => Assert.Equal(schedule.ClosedAt, sheet.AbsentAt));
        }

        // Simulate a committed close whose attendance phase has not run yet.
        var pending = await SetupAsync(ExamScheduleStatus.Open);
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.FindAsync(pending.ScheduleId);
            schedule!.AttendancePolicyVersion = 1;
            schedule.Status = ExamScheduleStatus.Closed;
            schedule.ClosedAt = _clock.Now;
            await db.SaveChangesAsync();
        }
        _clock.Now = _clock.Now.AddMinutes(1);
        await using var repository = new ExamAttendanceFinalizationRepository(_baseFactory.DatabaseOptions);
        Assert.Contains(pending.ScheduleId, await repository.GetDueScheduleIdsAsync(_clock.Now, 50, default));
        var finalizer = new ExamAttendanceFinalizationService(repository, _clock, NullLogger<ExamAttendanceFinalizationService>.Instance);
        await finalizer.FinalizeDueAsync(default);
        await finalizer.FinalizeDueAsync(default);
        await using var verify = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var closed = await verify.ExamSchedules.FindAsync(pending.ScheduleId);
        Assert.NotNull(closed!.AttendanceFinalizedAt);
        var events = await verify.Set<ExamAttendanceEvent>().Where(x => x.Enrollment.ExamScheduleId == pending.ScheduleId).ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.Equal(closed.ClosedAt, e.EffectiveAt));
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
