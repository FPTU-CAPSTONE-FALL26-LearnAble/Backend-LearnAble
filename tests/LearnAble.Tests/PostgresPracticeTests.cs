using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace LearnAble.BE.Tests;
public sealed class PostgresPracticeTests
{
    [PostgresExamFact]
    public async Task Roomless_Practice_Persists_With_Real_Constraints_And_Transactions()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
        using var factory = new AudioApiFactory(options);
        using var workflow = new PracticeApiTests(factory);
        await workflow.Roomless_Practice_Roster_Attempt_Grading_Release_And_English_Excel_Work();
        await workflow.Scheduled_Session_Enforces_Window_Extra_Time_Roster_Immutability_And_Automatic_Deadline();
        await workflow.Stale_Rosters_And_Invalid_Final_Answers_Do_Not_Change_Persisted_State();
        await workflow.VerifyConcurrentStartsCreateOnlyOneAttempt();
        using var coding = new PracticeApiTests(factory);
        await coding.CodingPracticeFreezesTestsSelectsLastSubmitAndBlocksReleaseUntilGraded("cpp-gcc-9.2.0");
        using var sql = new PracticeApiTests(factory);
        await sql.CodingPracticeFreezesTestsSelectsLastSubmitAndBlocksReleaseUntilGraded("sql-sqlite-3.27.2");
    }
}
