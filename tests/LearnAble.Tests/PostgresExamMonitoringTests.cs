using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamMonitoringTests
{
    [PostgresExamFact]
    public async Task MonitoringQueriesTranslateAndForeignKeyRejectsOrphanState()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("127.0.0.1", settings.Host);
        Assert.StartsWith("learnable_exam_check_", settings.Database);
        await using var database = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options);
        var repository = new ExamMonitoringRepository(database);
        Assert.Empty(await repository.ListAsync(Guid.NewGuid(), default));
        Assert.Empty(await repository.AnswersAsync(Guid.NewGuid(), default));
        database.Add(new ExamAttemptMonitoringState { AttemptId = Guid.NewGuid(), ClientSessionId = Guid.NewGuid(),
            SequenceNumber = 1, LastSeenAt = DateTimeOffset.UtcNow });
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }
}
