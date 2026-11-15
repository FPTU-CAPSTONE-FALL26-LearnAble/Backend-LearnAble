using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamShiftAllocationTests
{
    private sealed class FailureAfterFlush : SaveChangesInterceptor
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

    private static DbContextOptions<LearnAbleDbContext> Options(SaveChangesInterceptor? interceptor = null)
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a migrated disposable local learnable_exam_check_* database.");
        }
        var builder = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection);
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }
        return builder.Options;
    }

    [PostgresExamFact]
    public async Task Failure_Rolls_Back_And_Concurrent_Retry_Creates_One_Allocation()
    {
        var interceptor = new FailureAfterFlush();
        var options = Options(interceptor);
        using var factory = new AudioApiFactory(options);
        using var api = new ExamShiftAllocationApiTests(factory);
        var scenario = await api.Setup();
        var (plan, tag) = await api.Preview(scenario);
        interceptor.Armed = true;
        var failed = await api.Send(scenario, "/allocation", HttpMethod.Post, ExamShiftAllocationApiTests.ApplyBody(scenario, plan), tag);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamEnrollments.AnyAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.False(await db.StudentExamSheets.AnyAsync(item => item.Enrollment.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.False(await db.InvigilatorAssignments.AnyAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.False(await db.AuditLogs.AnyAsync(item => item.EntityId == scenario.Request.RequestId));
        }
        var responses = await Task.WhenAll(
            api.Send(scenario, "/allocation", HttpMethod.Post, ExamShiftAllocationApiTests.ApplyBody(scenario, plan), tag),
            api.Send(scenario, "/allocation", HttpMethod.Post, ExamShiftAllocationApiTests.ApplyBody(scenario, plan), tag));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var first = await ExamScheduleBulkApiTests.Data(responses[0]);
        var second = await ExamScheduleBulkApiTests.Data(responses[1]);
        Assert.Equal(first.ToString(), second.ToString());
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(5, await db.ExamEnrollments.CountAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.Equal(5, await db.StudentExamSheets.CountAsync(item => item.Enrollment.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.Equal(3, await db.InvigilatorAssignments.CountAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.Equal(1, await db.AuditLogs.CountAsync(item => item.EntityId == scenario.Request.RequestId));
            var revision = await db.ExamShifts.Where(item => item.ExamShiftId == scenario.ShiftId).Select(item => item.Revision).SingleAsync();
            Assert.Equal(revision, first.GetProperty("revision").GetUInt32());
        }
    }

    [PostgresExamFact]
    public async Task Candidate_And_Import_Queries_Run_On_Postgres()
    {
        using var factory = new AudioApiFactory(Options());
        using var api = new ExamShiftAllocationApiTests(factory);
        await api.Candidates_And_Import_Resolve_Existing_Active_Lecturers_Without_Writes();
    }

    [PostgresExamFact]
    public async Task Linked_Slot_Candidates_And_Stale_Availability_Are_Checked_On_Postgres()
    {
        using var factory = new AudioApiFactory(Options());
        using var api = new ExamShiftAllocationApiTests(factory);
        await api.Linked_Availability_Filters_Candidates_And_Is_Rechecked_Before_Apply();
    }

    [PostgresExamFact]
    public async Task Competing_Shifts_Cannot_Allocate_The_Same_Students()
    {
        using var factory = new AudioApiFactory(Options());
        using var api = new ExamShiftAllocationApiTests(factory);
        var first = await api.Setup();
        var second = await api.Setup();
        second = second with { Request = second.Request with { Students = first.Request.Students } };
        var left = await api.Preview(first);
        var right = await api.Preview(second);
        var responses = await Task.WhenAll(
            api.Send(first, "/allocation", HttpMethod.Post, ExamShiftAllocationApiTests.ApplyBody(first, left.Plan), left.Tag),
            api.Send(second, "/allocation", HttpMethod.Post, ExamShiftAllocationApiTests.ApplyBody(second, right.Plan), right.Tag));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
    }
}
