using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAttemptTests
{
    internal async Task VerifyConcurrentStartAndEarlyCloseAsync()
    {
        var scenario = await SetupAsync();
        var startTask = StartAsync(scenario);
        var closeTask = SendAsync(HttpMethod.Post, $"/lecturer/exam-schedules/{scenario.ScheduleId}/close", scenario.Chief);
        await Task.WhenAll(startTask, closeTask);
        using var start = await startTask;
        using var close = await closeTask;
        await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var schedule = await db.ExamSchedules.FindAsync(scenario.ScheduleId);
        var active = await db.ExamAttempts.CountAsync(a => a.EnrollmentId == scenario.EnrollmentId && a.Status == ExamAttemptStatus.Active);
        if (close.StatusCode == HttpStatusCode.OK)
        {
            Assert.Equal(HttpStatusCode.Conflict, start.StatusCode);
            Assert.Equal(ExamScheduleStatus.Closed, schedule!.Status);
            Assert.Equal(0, active);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, close.StatusCode);
            Assert.Equal(HttpStatusCode.Created, start.StatusCode);
            Assert.Equal(ExamScheduleStatus.Open, schedule!.Status);
            Assert.Equal(1, active);
        }
    }
}
