using LearnAble.BE.Repositories;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class DesignTimeDbContextFactoryTests
{
    private static string FileContent(string database) =>
        $"DB_HOST=localhost\nDB_PORT=5432\nDB_NAME={database}\nDB_USER=test_only\nDB_PASSWORD='fake#password'\nDB_SSL_MODE=Disable\n";

    [Fact]
    public void FactoryFindsParentDotEnvWithoutSettingProcessVariables()
    {
        var root = Path.Combine(Path.GetTempPath(), "learnable-env-" + Guid.NewGuid().ToString("N"));
        var nested = Path.Combine(root, "src", "LearnAble.Repositories");
        var sentinel = "LEARNABLE_ENV_TEST_" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(nested);
        try
        {
            File.WriteAllText(Path.Combine(root, ".env"), FileContent("parent_database") + sentinel + "=must_not_be_exported\n");
            var result = new NpgsqlConnectionStringBuilder(LearnAbleDbContextFactory.BuildConnectionString(nested, _ => null));
            Assert.Equal("parent_database", result.Database);
            Assert.Equal("localhost", result.Host);
            Assert.Equal("fake#password", result.Password);
            Assert.Equal(SslMode.Disable, result.SslMode);
            Assert.Null(Environment.GetEnvironmentVariable(sentinel));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void ExplicitEnvironmentTakesPriorityOverNearestDotEnv()
    {
        var root = Path.Combine(Path.GetTempPath(), "learnable-env-" + Guid.NewGuid().ToString("N"));
        var nested = Path.Combine(root, "src");
        Directory.CreateDirectory(nested);
        try
        {
            File.WriteAllText(Path.Combine(root, ".env"), FileContent("parent_database"));
            File.WriteAllText(Path.Combine(nested, ".env"), FileContent("nearest_database"));
            var nearest = new NpgsqlConnectionStringBuilder(LearnAbleDbContextFactory.BuildConnectionString(nested, _ => null));
            Assert.Equal("nearest_database", nearest.Database);
            var overridden = new NpgsqlConnectionStringBuilder(LearnAbleDbContextFactory.BuildConnectionString(nested,
                name => name == "DB_NAME" ? "explicit_database" : null));
            Assert.Equal("explicit_database", overridden.Database);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void MissingSettingsAreStillRejected()
    {
        var root = Path.Combine(Path.GetTempPath(), "learnable-env-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.Throws<InvalidOperationException>(() => LearnAbleDbContextFactory.BuildConnectionString(root, _ => null));
        }
        finally { Directory.Delete(root, true); }
    }
}
