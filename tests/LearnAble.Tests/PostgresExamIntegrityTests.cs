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

public sealed class PostgresExamIntegrityTests
{
    private sealed class FailureAfterFlush : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<ExamAttemptIntegrityEvent>().Any())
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
    public async Task Review_Grading_Release_And_Active_Cancellation_Work_On_Postgres()
    {
        using var factory = new AudioApiFactory(Options());
        using var api = new ExamIntegrityApiTests(factory);
        await api.Pending_Report_Blocks_Grading_And_Dismissal_Allows_Normal_Grading();
        await api.Invalidation_Preserves_Submission_Evidence_And_Releases_Status_Without_A_Score();
        await api.Student_Can_Continue_And_Submit_While_Review_Is_Pending();
        await api.Examiner_Invalidating_An_Active_Attempt_Stops_Further_Answers_And_Submission();
    }

    [PostgresExamFact]
    public async Task Concurrent_Reports_And_Decisions_Are_Serialized_And_Flush_Failure_Rolls_Back()
    {
        var failure = new FailureAfterFlush();
        var options = Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new ExamIntegrityApiTests(factory);
        var scenario = await api.Setup();
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Report(scenario)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamAttemptIntegrityReviews.AnyAsync(review => review.AttemptId == scenario.AttemptId));
            Assert.False(await db.ExamAttemptIntegrityEvents.AnyAsync(entry => entry.AttemptId == scenario.AttemptId));
            Assert.False(await db.AuditLogs.AnyAsync(entry => entry.EntityId == scenario.AttemptId && entry.Action == "ExamIntegrityReported"));
        }
        var operationId = Guid.NewGuid();
        var reports = await Task.WhenAll(api.Report(scenario, operationId), api.Report(scenario, operationId));
        Assert.All(reports, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var tag = ExamGradingApiTests.Tag(reports[0]);
        var decisions = await Task.WhenAll(api.Resolve(scenario, tag, "Dismissed"), api.Resolve(scenario, tag, "Invalidated"));
        Assert.Single(decisions, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(decisions, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        await using var saved = new LearnAbleDbContext(options);
        Assert.Equal(2, await saved.ExamAttemptIntegrityEvents.CountAsync(entry => entry.AttemptId == scenario.AttemptId));
        var live = await api.Live();
        var liveReport = await api.Report(live);
        var liveTag = ExamGradingApiTests.Tag(liveReport);
        var decisionId = Guid.NewGuid();
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Resolve(live, liveTag, "Invalidated", decisionId)).StatusCode);
        await using (var afterFailure = new LearnAbleDbContext(options))
        {
            var active = await afterFailure.ExamAttempts.SingleAsync(attempt => attempt.AttemptId == live.AttemptId);
            Assert.Equal(ExamAttemptStatus.Active, active.Status);
            Assert.Null(active.FinalizedAt);
            Assert.Equal(ExamIntegrityStatus.PendingReview, (await afterFailure.ExamAttemptIntegrityReviews.SingleAsync(review => review.AttemptId == live.AttemptId)).Status);
            Assert.Equal(1, await afterFailure.ExamAttemptIntegrityEvents.CountAsync(entry => entry.AttemptId == live.AttemptId));
            Assert.False(await afterFailure.AuditLogs.AnyAsync(entry => entry.EntityId == live.AttemptId && entry.Action == "ExamIntegrityInvalidated"));
        }
        await ExamGradingApiTests.Data(await api.Resolve(live, liveTag, "Invalidated", decisionId));
    }

    [PostgresExamFact]
    public async Task Grading_And_New_Report_Cannot_Both_Succeed_And_History_Is_Immutable()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var api = new ExamIntegrityApiTests(factory);
        for (var iteration = 0; iteration < 3; iteration++)
        {
            var scenario = await api.Setup();
            var reportTask = api.Report(scenario);
            var gradeTask = api.AutoGrade(scenario);
            await Task.WhenAll(reportTask, gradeTask);
            await using var db = new LearnAbleDbContext(options);
            var hasGrade = await db.ExamResults.AnyAsync(result => result.AttemptId == scenario.AttemptId);
            var pending = await db.ExamAttemptIntegrityReviews.AnyAsync(review => review.AttemptId == scenario.AttemptId && review.Status == ExamIntegrityStatus.PendingReview);
            Assert.False(hasGrade && pending);
            Assert.NotEqual(reportTask.Result.IsSuccessStatusCode, gradeTask.Result.IsSuccessStatusCode);
        }
        var flagged = await api.Setup();
        await ExamGradingApiTests.Data(await api.Report(flagged));
        await using var evidence = new LearnAbleDbContext(options);
        var update = await Assert.ThrowsAsync<PostgresException>(() => evidence.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE exam_attempt_integrity_event SET reason = 'Changed' WHERE attempt_id = {flagged.AttemptId}"));
        Assert.Equal("23514", update.SqlState);
        var deletion = await Assert.ThrowsAsync<PostgresException>(() => evidence.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM exam_attempt_integrity_event WHERE attempt_id = {flagged.AttemptId}"));
        Assert.Equal("23514", deletion.SqlState);
        var assignment = await Assert.ThrowsAsync<PostgresException>(() => evidence.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO exam_grading_assignment(attempt_id, lecturer_id, assigned_by, assigned_at, revision)
            VALUES ({flagged.AttemptId}, {flagged.Lecturer.UserId}, {flagged.Examiner.UserId}, now(), {Guid.NewGuid()})
            """));
        Assert.Equal("23514", assignment.SqlState);
    }
}
