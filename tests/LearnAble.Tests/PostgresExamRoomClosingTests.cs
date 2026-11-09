using Xunit;
namespace LearnAble.BE.Tests;

public sealed class PostgresExamRoomClosingTests
{
    [PostgresExamFact]
    public async Task Closing_Retries_And_Postflush_Rollback_Preserve_Schedule_And_Audit()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        using var factory = new AudioApiFactory(PostgresNotificationTests.Options(failure));
        using var api = new ExamRoomOperationTests(factory);
        await api.Chief_Closes_After_End_And_Retry_Preserves_Closing_And_Audit();
        await api.VerifyCloseRollbackAsync(failure);
    }
}
