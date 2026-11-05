using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresBulkGradingAssignmentTests
{
    private sealed class BulkFailure : SaveChangesInterceptor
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
    public async Task Bulk_Assignment_Rolls_Back_All_Rows_And_Audits_And_Rejects_Concurrent_Stale_Batch()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        var failure = new BulkFailure();
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).AddInterceptors(failure).Options;
        using var factory = new AudioApiFactory(options);
        using var api = new ExamGradingApiTests(factory);
        var scenario = await api.Setup();
        var second = await api.AddBulkAttempt(scenario);
        var preview = await api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
        await ExamGradingApiTests.Data(preview);
        var tag = ExamGradingApiTests.Tag(preview);
        failure.Armed = true;
        var failed = await api.BulkAssign(scenario, new { lecturerId = scenario.Lecturer.UserId }, tag);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamGradingAssignments.AnyAsync(a => a.AttemptId == scenario.AttemptId || a.AttemptId == second));
            Assert.False(await db.AuditLogs.AnyAsync(a => a.Action == "BulkAssignEssayGrader" && a.EntityId == scenario.ScheduleId));
            Assert.False(await db.AuditLogs.AnyAsync(a => a.Action == "AssignEssayGrader" && (a.EntityId == scenario.AttemptId || a.EntityId == second)));
            var unchanged = await api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
            Assert.Equal(tag, ExamGradingApiTests.Tag(unchanged));
        }
        var responses = await Task.WhenAll(
            api.BulkAssign(scenario, new { lecturerId = scenario.Lecturer.UserId }, tag),
            api.BulkAssign(scenario, new { lecturerId = scenario.OtherLecturer.UserId }, tag));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        await using (var db = new LearnAbleDbContext(options))
        {
            var assigned = await db.ExamGradingAssignments.Where(a => a.AttemptId == scenario.AttemptId || a.AttemptId == second).ToListAsync();
            Assert.Equal(2, assigned.Count);
            Assert.Single(assigned.Select(a => a.LecturerId).Distinct());
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "BulkAssignEssayGrader" && a.EntityId == scenario.ScheduleId));
        }
    }
}
