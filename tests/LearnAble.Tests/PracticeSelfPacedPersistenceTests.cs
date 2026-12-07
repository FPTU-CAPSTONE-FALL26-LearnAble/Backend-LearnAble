using System.Reflection;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PracticeSelfPacedPersistenceTests
{
    [Fact]
    public void HistoryAndBestScoreQueriesTranslateToPostgresWithoutLoadingAnswerPayloadOrSourceCode()
    {
        using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=learnable_exam_check_translation;Username=test;Password=test_only").Options);
        var repository = new PracticeRepository(db);
        var method = typeof(PracticeRepository).GetMethod("Summaries", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var query = (IQueryable<PracticeAttemptSummary>)method.Invoke(repository, [Guid.NewGuid(), Guid.NewGuid(), true, new List<Guid> { Guid.NewGuid() }])!;
        var history = query.OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.AttemptNumber).Take(20).ToQueryString();
        var best = query.Where(a => a.TotalScore != null).OrderByDescending(a => a.TotalScore).Take(1).ToQueryString();
        Assert.Contains("LIMIT", history); Assert.Contains("LIMIT", best);
        Assert.DoesNotContain("SourceCode", history); Assert.DoesNotContain("PayloadJson", history);
    }

    [PostgresExamFact]
    public async Task SelfPacedConcurrentStartAndHistoryWorkWithRealPostgresConstraints()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!);
        Assert.Contains(connection.Host, new[] { "127.0.0.1", "localhost" }); Assert.StartsWith("learnable_exam_check_", connection.Database);
        using var factory = new AudioApiFactory(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection.ConnectionString).Options);
        using var workflow = new PracticeApiTests(factory);
        await workflow.VerifySelfPacedConcurrentStarts();
        await workflow.SelfPacedKeepsIndependentAttemptsAndIdempotentStartWithoutRosterOrDeadline();
        await workflow.SelfPacedAutoReleasesOnlyAfterManualGradingAndHonorsAnswerPolicy(false);
    }
}
