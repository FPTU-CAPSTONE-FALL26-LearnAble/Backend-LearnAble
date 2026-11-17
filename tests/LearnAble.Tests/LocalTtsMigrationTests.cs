using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LocalTtsMigrationTests
{
    [Fact]
    public void MergedSnapshotMatchesCurrentRuntimeModel()
    {
        using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseNpgsql("Host=localhost;Database=tts_script_only;Username=script_only").Options);
        var assembly = db.GetService<IMigrationsAssembly>();
        var snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(assembly.ModelSnapshot!.Model, designTime: true);
        var model = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var changes = db.GetService<IMigrationsModelDiffer>().GetDifferences(snapshot.GetRelationalModel(), model.GetRelationalModel());
        var descriptions = changes.Select(operation => operation switch
        {
            ColumnOperation column => $"{operation.GetType().Name}: {column.Table}.{column.Name}",
            CreateTableOperation table => $"CreateTable: {table.Name}",
            InsertDataOperation data => $"InsertData: {data.Table}",
            UpdateDataOperation data => $"UpdateData: {data.Table} [{string.Join(",", data.Columns)}]",
            DeleteDataOperation data => $"DeleteData: {data.Table}",
            _ => operation.GetType().Name
        }).ToArray();
        Assert.True(changes.Count == 0, string.Join("; ", descriptions));
    }

    [Fact]
    public void LatestMigrationTargetRetainsTheMergedSnapshotModel()
    {
        using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseNpgsql("Host=localhost;Database=tts_script_only;Username=script_only").Options);
        var assembly = db.GetService<IMigrationsAssembly>();
        var initializer = db.GetService<IModelRuntimeInitializer>();
        var snapshot = initializer.Initialize(assembly.ModelSnapshot!.Model, designTime: true);
        var latestMigrationId = assembly.Migrations.Keys.OrderBy(id => id, StringComparer.Ordinal).Last();
        var latestMigration = assembly.CreateMigration(assembly.Migrations[latestMigrationId], db.Database.ProviderName!);
        var target = initializer.Initialize(latestMigration.TargetModel, designTime: true);
        Assert.False(db.GetService<IMigrationsModelDiffer>().HasDifferences(snapshot.GetRelationalModel(), target.GetRelationalModel()));
    }

    [Fact]
    public void MigrationOnlyAddsLocalTtsTablesAndIndexes()
    {
        var migration = new AddLocalMaterialTts();
        Assert.Equal(new[] { "material_slide", "slide_audio", "tts_agent_registration", "tts_generation_job" },
            migration.UpOperations.OfType<CreateTableOperation>().Select(t => t.Name).OrderBy(n => n));
        Assert.All(migration.UpOperations, op => Assert.True(op is CreateTableOperation or CreateIndexOperation));
        Assert.Contains(migration.UpOperations.OfType<CreateIndexOperation>(), i => i.Table == "slide_audio" && i.IsUnique && i.Columns.SequenceEqual(new[] { "slide_id", "version" }));
        Assert.Contains(migration.UpOperations.OfType<CreateIndexOperation>(), i => i.Table == "tts_generation_job" && i.IsUnique && i.Columns.SequenceEqual(new[] { "lecturer_id", "request_key" }));
    }

    [Fact]
    public void PracticeUpgradeAndRollbackPreserveLocalTtsTables()
    {
        using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseNpgsql("Host=localhost;Database=tts_script_only;Username=script_only").Options);
        var assembly = db.GetService<IMigrationsAssembly>();
        var localTts = Assert.Single(assembly.Migrations.Keys, id => id.EndsWith("_AddLocalMaterialTts", StringComparison.Ordinal));
        var practice = Assert.Single(assembly.Migrations.Keys, id => id.EndsWith("_AddLecturerPracticeSessions", StringComparison.Ordinal));
        var migrator = db.GetService<IMigrator>();
        var upgrade = migrator.GenerateScript(localTts, practice);
        var rollback = migrator.GenerateScript(practice, localTts);

        foreach (var table in new[] { "practice_session", "practice_participant", "practice_attempt", "practice_answer" })
        {
            Assert.Contains($"CREATE TABLE {table} (", upgrade);
            Assert.Contains($"DROP TABLE {table};", rollback);
        }

        foreach (var table in new[] { "material_slide", "slide_audio", "tts_agent_registration", "tts_generation_job" })
        {
            Assert.DoesNotContain($"DROP TABLE {table}", upgrade);
            Assert.DoesNotContain($"DROP TABLE {table}", rollback);
        }
    }

    [Fact]
    public void PostgreSqlUpgradeAndRollbackGenerateWithoutDatabaseConnection()
    {
        using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseNpgsql("Host=localhost;Database=tts_script_only;Username=script_only").Options);
        var assembly = db.GetService<IMigrationsAssembly>();
        var id = Assert.Single(assembly.Migrations.Keys, k => k.EndsWith("_AddLocalMaterialTts", StringComparison.Ordinal));
        var previous = assembly.Migrations.Keys.Where(k => string.CompareOrdinal(k, id) < 0).Max()!;
        var migrator = db.GetService<IMigrator>();
        var up = migrator.GenerateScript(previous, id);
        Assert.Contains("CREATE TABLE material_slide", up);
        Assert.DoesNotContain("DROP TABLE", up);
        var down = migrator.GenerateScript(id, previous);
        Assert.Contains("DROP TABLE tts_generation_job", down);
        Assert.DoesNotContain("DROP TABLE learning_material", down);
    }
}
