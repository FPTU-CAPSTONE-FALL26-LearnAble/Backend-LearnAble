using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.Audio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresQuestionImageTests
{
    private sealed class FailureAfterFlush : SaveChangesInterceptor
    {
        public bool Armed { get; set; }
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<QuestionImage>().Any())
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
    public async Task Ordering_Activation_Snapshots_And_Student_Images_Work_On_Postgres()
    {
        using var factory = new AudioApiFactory(Options());
        using var api = new QuestionImageApiTests(factory);
        await api.Describe_Reorder_And_Delete_Update_Narration_And_Invalidate_Approval();
        await api.Published_And_Cloned_Papers_Retain_Independent_Images_After_Source_Deletion();
        await api.Student_And_Grader_Receive_Images_From_The_Attempt_Snapshot();
    }

    [PostgresExamFact]
    public async Task Concurrent_Uploads_Respect_Revision_And_Database_Enforces_Quota_And_Identity()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var api = new QuestionImageApiTests(factory);
        var scenario = await api.Setup();
        for (var index = 0; index < 4; index++)
        {
            await api.Add(scenario, "Image " + index);
        }
        var current = await api.Get(scenario);
        var tag = current.Headers.ETag!.Tag;
        var uploads = await Task.WhenAll(api.Upload(scenario, tag, "Concurrent image A"), api.Upload(scenario, tag, "Concurrent image B"));
        Assert.Single(uploads, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(uploads, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        await using var db = new LearnAbleDbContext(options);
        Assert.Equal(5, await db.QuestionImages.CountAsync(image => image.QuestionId == scenario.QuestionId));
        Assert.Equal(5, factory.Storage.Objects.Keys.Count(key => key.Contains(scenario.QuestionId.ToString("N"), StringComparison.Ordinal)));
        var quota = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO question_image(image_id, question_id, bucket, object_key, original_file_name, content_type,
                size_bytes, content_sha256, width, height, description, display_order, created_at, updated_at)
            SELECT {Guid.NewGuid()}, question_id, bucket, {Guid.NewGuid().ToString()}, original_file_name, content_type,
                size_bytes, content_sha256, width, height, description, 6, created_at, updated_at
            FROM question_image WHERE question_id = {scenario.QuestionId} LIMIT 1
            """));
        Assert.Equal("23514", quota.SqlState);
        var immutable = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE question_image SET object_key = 'replacement.png' WHERE question_id = {scenario.QuestionId}"));
        Assert.Equal("23514", immutable.SqlState);
        var emptyDescription = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE question_image SET description = '' WHERE question_id = {scenario.QuestionId}"));
        Assert.Equal("23514", emptyDescription.SqlState);
    }

    [PostgresExamFact]
    public async Task Failed_Flush_Rolls_Back_Metadata_Narration_Audit_And_Cleans_The_Upload()
    {
        var failure = new FailureAfterFlush();
        var options = Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new QuestionImageApiTests(factory);
        var scenario = await api.Setup();
        var state = await api.Get(scenario);
        var tag = state.Headers.ETag!.Tag;
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Upload(scenario, tag)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.QuestionImages.AnyAsync(image => image.QuestionId == scenario.QuestionId));
            Assert.Equal(Guid.Empty, (await db.Questions.SingleAsync(question => question.QuestionId == scenario.QuestionId)).ImageRevision);
            var narration = await db.QuestionAudioGenerations.SingleAsync(generation => generation.QuestionId == scenario.QuestionId && generation.OptionId == null);
            Assert.Equal(AudioGenerationText.Hash("Question with a diagram"), narration.ContentSha256);
            Assert.False(await db.AuditLogs.AnyAsync(audit => audit.Action == "UploadQuestionImage" && EF.Functions.JsonContains(audit.Changes, "{\"questionId\":\"" + scenario.QuestionId + "\"}")));
        }
        Assert.DoesNotContain(factory.Storage.Objects.Keys, key => key.Contains(scenario.QuestionId.ToString("N"), StringComparison.Ordinal));
        await QuestionImageApiTests.Data(await api.Upload(scenario, tag), HttpStatusCode.Created);
    }
}
