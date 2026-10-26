using LearnAble.BE.Repositories.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LearnAble.BE.Repositories;
public sealed class LearnAbleDbContextFactory : IDesignTimeDbContextFactory<LearnAbleDbContext>
{
    public LearnAbleDbContext CreateDbContext(string[] args)
    {
        var connection = DatabaseConnectionSettings.Create(
            Environment.GetEnvironmentVariable("DB_HOST"),
            Environment.GetEnvironmentVariable("DB_PORT"),
            Environment.GetEnvironmentVariable("DB_NAME"),
            Environment.GetEnvironmentVariable("DB_USER"),
            Environment.GetEnvironmentVariable("DB_PASSWORD"),
            Environment.GetEnvironmentVariable("DB_SSL_MODE")
        );
        return new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options);
    }
}
