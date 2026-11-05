using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamGradingTests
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

    [PostgresExamFact]
    public async Task Grading_Persists_Atomically_And_Concurrent_Markers_Cannot_Overwrite()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        var failure = new FailureAfterFlush();
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).AddInterceptors(failure).Options;
        using var factory = new AudioApiFactory(options);
        using var api = new ExamGradingApiTests(factory);
        var s = await api.Setup();
        var preview = await api.Send(HttpMethod.Get, $"/examschedules/{s.ScheduleId}/results", s.Examiner);
        await ExamGradingApiTests.Data(preview);
        failure.Armed = true;
        var failed = await api.Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: ExamGradingApiTests.Tag(preview));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using var db = new LearnAbleDbContext(options);
        Assert.False(await db.ExamResults.AnyAsync(r => r.AttemptId == s.AttemptId));
        Assert.False(await db.ExamQuestionResults.AnyAsync(r => r.AttemptId == s.AttemptId));
        Assert.False(await db.AuditLogs.AnyAsync(a => a.Action == "AutoGradeExamSchedule" && a.EntityId == s.ScheduleId));
        var success = await api.Send(HttpMethod.Post, $"/examschedules/{s.ScheduleId}/results/auto-grade", s.Examiner, etag: ExamGradingApiTests.Tag(preview));
        await ExamGradingApiTests.Data(success);
        var assignment = await api.Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner);
        await ExamGradingApiTests.Data(await api.Send(HttpMethod.Put, $"/exam-attempts/{s.AttemptId}/grading-assignment", s.Examiner,
            new { lecturerId = s.Lecturer.UserId }, ExamGradingApiTests.Tag(assignment)));
        var detail = await api.Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer);
        var tag = ExamGradingApiTests.Tag(detail);
        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 1 }, tag),
            api.Send(HttpMethod.Put, $"/lecturer/exam-attempts/{s.AttemptId}/grading/questions/{s.EssayId}", s.Lecturer, new { score = 2 }, tag));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.PreconditionFailed);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.EntityId == s.AttemptId && a.Action == "GradeEssay"));
    }
}
