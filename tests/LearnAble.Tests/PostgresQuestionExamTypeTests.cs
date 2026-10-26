using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresQuestionExamTypeTests
{
    [PostgresExamFact]
    public async Task RenamedKeyRequiredClassificationAndForeignKeyAreEnforced()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("localhost" or "127.0.0.1") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
        await using var db = new LearnAbleDbContext(options);
        var names = await db.Database.SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_schema='public' AND table_name='exam_type'").ToListAsync();
        Assert.Contains("exam_type_id", names);
        Assert.DoesNotContain("id", names);
        Assert.False(await db.Questions.AnyAsync(x => x.ExamTypeId == Guid.Empty));
        var nullable = await db.Database.SqlQueryRaw<string>("SELECT is_nullable AS \"Value\" FROM information_schema.columns WHERE table_schema='public' AND table_name='question' AND column_name='exam_type_id'").SingleAsync();
        Assert.Equal("NO", nullable);
        var topic = await db.Topics.FirstAsync();
        var lecturer = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Lecturer);
        db.Add(new Question { TopicId = topic.TopicId, CreatedBy = lecturer.UserId, Content = "Invalid classification",
            ExamTypeId = Guid.NewGuid(), QuestionType = QuestionType.Single });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }
}
