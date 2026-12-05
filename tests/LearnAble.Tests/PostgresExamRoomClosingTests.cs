using Xunit;
namespace LearnAble.BE.Tests;

public sealed class PostgresExamRoomClosingTests
{
    [PostgresExamFact]
    public async Task EarlyCloseAndStartingAnAttemptCannotBothSucceed()
    {
        using var factory = new AudioApiFactory(PostgresNotificationTests.Options(new PostgresNotificationTests.FailureAfterFlush()));
        using var api = new ExamAttemptTests(factory);
        await api.VerifyConcurrentStartAndEarlyCloseAsync();
    }

    [PostgresExamFact]
    public async Task Closing_Retries_And_Postflush_Rollback_Preserve_Schedule_And_Audit()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        using var factory = new AudioApiFactory(PostgresNotificationTests.Options(failure));
        using var api = new ExamRoomOperationTests(factory);
        await api.Chief_Closes_And_Retry_Preserves_Closing_And_Audit(false);
        await api.Chief_Closes_And_Retry_Preserves_Closing_And_Audit(true);
        await api.VerifyCloseRollbackAsync(failure);
    }
}
