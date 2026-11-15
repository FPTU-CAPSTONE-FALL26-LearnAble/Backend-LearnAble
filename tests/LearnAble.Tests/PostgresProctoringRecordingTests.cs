using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresProctoringRecordingTests
{
    private sealed class FailureAfterFlush : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<ProctoringRecording>().Any())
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
    public async Task Video_Upload_Playback_And_Retention_Work_On_Postgres()
    {
        using var factory = new AudioApiFactory(Options());
        using var api = new ProctoringRecordingApiTests(factory);
        await api.Real_Video_Upload_Recovery_Completion_And_Playback_Work_Without_Public_Files();
        await api.Maintenance_Marks_Missing_Recordings_And_Deletes_Expired_Files();
    }

    [PostgresExamFact]
    public async Task Concurrent_Creation_And_Segment_Registration_Stay_Idempotent_And_Flush_Failure_Rolls_Back()
    {
        var failure = new FailureAfterFlush();
        var options = Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new ProctoringRecordingApiTests(factory);
        var scenario = await api.Setup(startRecording: false);
        failure.Armed = true;
        var failed = await api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/recordings", new { scenario.ClientRecordingId });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ProctoringRecordings.AnyAsync(item => item.AttemptId == scenario.AttemptId));
            Assert.False(await db.AuditLogs.AnyAsync(item => item.Action == "StartProctoringRecording" &&
                EF.Functions.JsonContains(item.Changes, "{\"attemptId\":\"" + scenario.AttemptId + "\"}")));
        }
        var created = await Task.WhenAll(
            api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/recordings", new { scenario.ClientRecordingId }),
            api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/recordings", new { scenario.ClientRecordingId }));
        Assert.Single(created, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(created, response => response.StatusCode == HttpStatusCode.OK);
        var body = await ProctoringRecordingApiTests.Data(created.Single(response => response.StatusCode == HttpStatusCode.Created), HttpStatusCode.Created);
        scenario = scenario with { RecordingId = body.GetProperty("recordingId").GetGuid() };
        var registered = await Task.WhenAll(api.Register(scenario, 1), api.Register(scenario, 1));
        Assert.All(registered, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(1, await db.ProctoringRecordingSegments.CountAsync(item => item.RecordingId == scenario.RecordingId));
        }
        // A recording row lock must not block the independent exam-attempt row lock used by submission.
        await using var holder = new LearnAbleDbContext(options);
        await using var held = await holder.Database.BeginTransactionAsync();
        await holder.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM proctoring_recording WHERE recording_id = {scenario.RecordingId} FOR UPDATE");
        var submit = api.Send(scenario.Exam.Student, HttpMethod.Post, $"/exam-attempts/{scenario.AttemptId}/submit",
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() });
        var response = await submit.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await held.RollbackAsync();
    }

    [PostgresExamFact]
    public async Task Foreign_Keys_And_Verified_Segment_Constraints_Are_Enforced()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var api = new ProctoringRecordingApiTests(factory);
        var scenario = await api.Setup();
        await ProctoringRecordingApiTests.Data(await api.Register(scenario, 1));
        await using (var db = new LearnAbleDbContext(options))
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE proctoring_recording_segment SET status = 'Ready', verified_at = now() WHERE recording_id = {scenario.RecordingId}"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }
        await using (var db = new LearnAbleDbContext(options))
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE exam_attempt SET recording_retention_days = 90 WHERE attempt_id = {scenario.AttemptId}"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }
        await api.UploadAndComplete(scenario);
        await using (var db = new LearnAbleDbContext(options))
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE proctoring_recording_segment SET status = 'PendingUpload' WHERE recording_id = {scenario.RecordingId}"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }
        await using (var db = new LearnAbleDbContext(options))
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM exam_attempt WHERE attempt_id = {scenario.AttemptId}"));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        }
    }
}
