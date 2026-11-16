using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LearningAssistantMigrationTests
{
    [Fact]
    public void Migration_only_adds_assistant_tables_and_indexes()
    {
        var migration = new AddLearningAssistant();
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToList();
        Assert.Equal(new[] { "assistant_citation", "assistant_conversation", "assistant_message", "assistant_tool_invocation", "knowledge_chunk" },
            tables.Select(t => t.Name).OrderBy(n => n).ToArray());
        Assert.All(migration.UpOperations, operation =>
            Assert.True(operation is CreateTableOperation or CreateIndexOperation));
        Assert.Equal("real[]", Assert.Single(tables.Single(t => t.Name == "knowledge_chunk").Columns, c => c.Name == "Embedding").ColumnType);
        Assert.Contains(migration.UpOperations.OfType<CreateIndexOperation>(), i =>
            i.Table == "assistant_citation" && i.IsUnique && i.Columns.SequenceEqual(new[] { "MessageId", "SourceId" }));
        Assert.Equal(tables.Select(t => t.Name).OrderBy(n => n),
            migration.DownOperations.Cast<DropTableOperation>().Select(t => t.Name).OrderBy(n => n));
    }

    [Fact]
    public void Postgres_generates_upgrade_and_rollback_without_a_database_connection()
    {
        using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseNpgsql("Host=localhost;Database=assistant_script_only;Username=script_only").Options);
        var migrations = db.GetService<IMigrationsAssembly>();
        var assistant = Assert.Single(migrations.Migrations.Keys, id => id.EndsWith("_AddLearningAssistant", StringComparison.Ordinal));
        var previous = migrations.Migrations.Keys.Where(id => string.CompareOrdinal(id, assistant) < 0).Max()!;
        var migrator = db.GetService<IMigrator>();
        var upgrade = migrator.GenerateScript(previous, assistant);
        Assert.Contains("CREATE TABLE assistant_conversation", upgrade);
        Assert.Contains("CREATE TABLE knowledge_chunk", upgrade);
        Assert.DoesNotContain("DROP TABLE", upgrade);
        var rollback = migrator.GenerateScript(assistant, previous);
        Assert.Contains("DROP TABLE assistant_conversation", rollback);
        Assert.DoesNotContain("DROP TABLE learning_material", rollback);
    }
}
