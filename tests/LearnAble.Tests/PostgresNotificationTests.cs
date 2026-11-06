using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresNotificationTests
{
    internal sealed class FailureAfterFlush : SaveChangesInterceptor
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
    internal static DbContextOptions<LearnAbleDbContext> Options(SaveChangesInterceptor? interceptor = null)
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        var builder = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection);
        if (interceptor is not null) builder.AddInterceptors(interceptor);
        return builder.Options;
    }

    [PostgresExamFact]
    public async Task Publication_Rolls_Back_All_Receipts_And_Concurrent_Publish_And_Read_Are_Safe()
    {
        var failure = new FailureAfterFlush();
        var options = Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new NotificationApiTests(factory);
        var s = await api.Setup();
        var (id, tag) = await api.Draft(s);
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.UserNotifications.AnyAsync(receipt => receipt.NotificationId == id));
            Assert.Equal(LearnAble.BE.Repositories.Enums.NotificationStatus.Draft, (await db.Notifications.SingleAsync(notification => notification.NotificationId == id)).Status);
        }
        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag),
            api.Send(HttpMethod.Post, $"/notifications/{id}/publish", s.Staff, tag: tag));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        var reads = await Task.WhenAll(
            api.Send(HttpMethod.Patch, $"/me/notifications/{id}/read", s.Exam.Students[0]),
            api.Send(HttpMethod.Patch, $"/me/notifications/{id}/read", s.Exam.Students[0]));
        var updated = 0;
        foreach (var read in reads) updated += (await NotificationApiTests.Data(read)).GetProperty("updatedCount").GetInt32();
        Assert.Equal(1, updated);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(2, await db.UserNotifications.CountAsync(receipt => receipt.NotificationId == id));
            Assert.NotNull((await db.UserNotifications.SingleAsync(receipt => receipt.NotificationId == id && receipt.UserId == s.Exam.Students[0].UserId)).ReadAt);
        }
        // Exercise Admin directory, global deliveries, PostgreSQL query filters and read permissions.
        await api.Admin_Can_Send_Across_Schools_Without_Expanding_Users_Api_Access();
    }
}
