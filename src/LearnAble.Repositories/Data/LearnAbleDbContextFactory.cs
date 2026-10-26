using DotNetEnv;
using LearnAble.BE.Repositories.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LearnAble.BE.Repositories;

public sealed class LearnAbleDbContextFactory : IDesignTimeDbContextFactory<LearnAbleDbContext>
{
    public LearnAbleDbContext CreateDbContext(string[] args)
    {
        var connection = BuildConnectionString(Directory.GetCurrentDirectory(), Environment.GetEnvironmentVariable);
        return new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options);
    }

    public static string BuildConnectionString(string startDirectory, Func<string, string?> readEnvironment)
    {
        var fileValues = new Dictionary<string, string>(StringComparer.Ordinal);
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            var path = Path.Combine(directory.FullName, ".env");
            if (File.Exists(path))
            {
                // Parse without mutating process environment. Explicit DB_* values
                // supplied by the shell/deployment take priority over the local file.
                foreach (var entry in Env.NoEnvVars().Load(path))
                {
                    fileValues[entry.Key] = entry.Value;
                }
                break;
            }
            directory = directory.Parent;
        }

        string? Read(string name) => readEnvironment(name) ?? fileValues.GetValueOrDefault(name);
        return DatabaseConnectionSettings.Create(
            Read("DB_HOST"), Read("DB_PORT"), Read("DB_NAME"),
            Read("DB_USER"), Read("DB_PASSWORD"), Read("DB_SSL_MODE"));
    }
}
