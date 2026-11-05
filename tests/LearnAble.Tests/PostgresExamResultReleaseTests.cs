using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamResultReleaseTests
{
    private sealed class ReleaseFailure : SaveChangesInterceptor
    {
        public bool Armed { get; set; }
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed)
            {
                Armed = false;
                throw new RepositoryException(PersistenceFailure.Storage);
            }
            return ValueTask.FromResult(result);
        }
    }

    [PostgresExamFact]
    public async Task Release_Rolls_Back_With_Audit_And_Serializes_With_Essay_Changes()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        var failure = new ReleaseFailure();
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).AddInterceptors(failure).Options;
        using var factory = new AudioApiFactory(options);
        using var api = new ExamGradingApiTests(factory);
        var s = await api.Setup();
        await api.Grade(s);
        await api.Assign(s);
        await api.ScoreEssay(s);
        await api.Review(s);
        var preview = await api.Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: ExamGradingApiTests.Tag(preview))).StatusCode);
        await using var db = new LearnAbleDbContext(options);
        Assert.Null((await db.ExamSchedules.AsNoTracking().SingleAsync(x => x.ExamScheduleId == s.ScheduleId)).ResultsReleasedAt);
        Assert.False(await db.AuditLogs.AnyAsync(a => a.Action == "ReleaseExamScheduleResults" && a.EntityId == s.ScheduleId));
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student)).StatusCode);
        var detail = await api.Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        var outcomes = await Task.WhenAll(
            api.Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/release", s.Examiner, etag: ExamGradingApiTests.Tag(preview)),
            api.Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 2 }, ExamGradingApiTests.Tag(detail)));
        Assert.Single(outcomes, r => r.StatusCode == HttpStatusCode.OK);
        if (outcomes[0].StatusCode == HttpStatusCode.OK)
        {
            Assert.Equal(HttpStatusCode.Conflict, outcomes[1].StatusCode);
            Assert.Equal(5.5m, (await ExamGradingApiTests.Data(await api.Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student))).GetProperty("totalScore").GetDecimal());
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "ReleaseExamScheduleResults" && a.EntityId == s.ScheduleId));
        }
        else
        {
            Assert.Equal(HttpStatusCode.PreconditionFailed, outcomes[0].StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await api.Send(HttpMethod.Get, $"/me/exam-schedules/{s.ScheduleId}/result", s.Student)).StatusCode);
            Assert.False(await db.AuditLogs.AnyAsync(a => a.Action == "ReleaseExamScheduleResults" && a.EntityId == s.ScheduleId));
        }
    }
}
