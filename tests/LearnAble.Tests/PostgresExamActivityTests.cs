using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamActivityTests
{
    private sealed class FailureAfterFlush : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<ExamActivityLog>().Any())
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
        var settings = new NpgsqlConnectionStringBuilder(connection);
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
    public async Task Concurrent_Retries_And_Flush_Failure_Preserve_Atomic_Idempotent_Batches()
    {
        var failure = new FailureAfterFlush();
        var options = Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new ExamActivityApiTests(factory);
        var scenario = await api.Setup();
        api.Clock.Now = api.Clock.Now.AddSeconds(5);
        var activity = ExamActivityApiTests.Event(elapsed: 1000);
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Batch(scenario, activity)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamActivityLogs.AnyAsync(item => item.AttemptId == scenario.AttemptId));
            var session = await db.ExamActivitySessions.SingleAsync(item => item.SessionId == scenario.SessionId);
            Assert.Equal(session.ServerStartedAt, session.LastReceivedAt);
        }
        var results = await Task.WhenAll(api.Batch(scenario, activity), api.Batch(scenario, activity));
        var responses = await Task.WhenAll(results.Select(response => ExamActivityApiTests.Data(response)));
        Assert.Equal(1, responses.Sum(body => body.GetProperty("acceptedEventIds").GetArrayLength()));
        Assert.Equal(1, responses.Sum(body => body.GetProperty("duplicateEventIds").GetArrayLength()));
        var clientSessionId = Guid.NewGuid();
        var sessionBody = new { clientSessionId, clientStartedAt = api.Clock.Now, schemaVersion = 1 };
        var sessions = await Task.WhenAll(
            api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/activity-sessions", sessionBody),
            api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/activity-sessions", sessionBody));
        var created = await Task.WhenAll(sessions.Select(response => ExamActivityApiTests.Data(response)));
        Assert.Equal(created[0].GetProperty("sessionId").GetGuid(), created[1].GetProperty("sessionId").GetGuid());
        await api.Only_Owner_Can_Write_And_Only_Authorized_Exam_Personnel_Can_Read();
        await api.Retention_Deletes_Events_And_Sessions_And_Access_Expires();
    }

    [PostgresExamFact]
    public async Task Database_Rejects_Evidence_Updates_Snapshot_Changes_And_Cross_Attempt_References()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var api = new ExamActivityApiTests(factory);
        var scenario = await api.Setup();
        await ExamActivityApiTests.Data(await api.Batch(scenario, ExamActivityApiTests.Event()));
        var other = await api.Setup();
        await using var db = new LearnAbleDbContext(options);
        var immutableLog = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE exam_activity_log SET metadata = '{{}}'::jsonb WHERE attempt_id = {scenario.AttemptId}"));
        Assert.Equal("23514", immutableLog.SqlState);
        var immutableSession = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE exam_activity_session SET expires_at = expires_at + interval '1 day' WHERE session_id = {scenario.SessionId}"));
        Assert.Equal("23514", immutableSession.SqlState);
        var immutablePolicy = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE exam_attempt SET activity_retention_days = 60 WHERE attempt_id = {scenario.AttemptId}"));
        Assert.Equal("23514", immutablePolicy.SqlState);
        var wrongSession = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO exam_activity_log(activity_id, attempt_id, session_id, client_event_id, sequence_number, event_type,
                occurred_at, received_at, client_elapsed_ms, attempt_offset_ms, time_basis, exam_question_id, metadata, event_hash)
            SELECT {Guid.NewGuid()}, {other.AttemptId}, session_id, {Guid.NewGuid()}, 2, event_type,
                occurred_at, received_at, client_elapsed_ms, attempt_offset_ms, time_basis, NULL, metadata, event_hash
            FROM exam_activity_log WHERE attempt_id = {scenario.AttemptId}
            """));
        Assert.Equal("23503", wrongSession.SqlState);
        var unknownType = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO exam_activity_log(activity_id, attempt_id, session_id, client_event_id, sequence_number, event_type,
                occurred_at, received_at, client_elapsed_ms, attempt_offset_ms, time_basis, exam_question_id, metadata, event_hash)
            SELECT {Guid.NewGuid()}, attempt_id, session_id, {Guid.NewGuid()}, 2, 'KEY_DOWN',
                occurred_at, received_at, client_elapsed_ms, attempt_offset_ms, time_basis, NULL, metadata, event_hash
            FROM exam_activity_log WHERE attempt_id = {scenario.AttemptId}
            """));
        Assert.Equal("23514", unknownType.SqlState);
        var wrongQuestion = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO exam_activity_log(activity_id, attempt_id, session_id, client_event_id, sequence_number, event_type,
                occurred_at, received_at, client_elapsed_ms, attempt_offset_ms, time_basis, exam_question_id, metadata, event_hash)
            SELECT {Guid.NewGuid()}, attempt_id, session_id, {Guid.NewGuid()}, 2, event_type,
                occurred_at, received_at, client_elapsed_ms, attempt_offset_ms, time_basis, {other.Exam.Paper.SingleId}, metadata, event_hash
            FROM exam_activity_log WHERE attempt_id = {scenario.AttemptId}
            """));
        Assert.Equal("23503", wrongQuestion.SqlState);
    }

    [PostgresExamFact]
    public async Task Activity_Lock_Does_Not_Block_Submission_And_Viewer_Uses_Recording_Timeline()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var api = new ExamActivityApiTests(factory);
        var scenario = await api.Setup();
        await using var db = new LearnAbleDbContext(options);
        var repository = new ExamActivityRepository(db);
        await using var activityLock = await repository.BeginWriteAsync(scenario.AttemptId, default);
        var submission = api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/submit",
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() });
        var response = await submission.WaitAsync(TimeSpan.FromSeconds(10));
        await ExamActivityApiTests.Data(response);
        await activityLock!.CommitAsync();
        await api.Viewer_Returns_Approximate_Video_References_And_Explicit_Unavailable_States();
    }
}
