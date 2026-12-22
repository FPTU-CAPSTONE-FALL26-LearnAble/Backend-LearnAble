using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresFaceSignInTests
{
    [PostgresExamFact]
    public async Task CandidateQueryTranslatesAndConcurrentTicketConsumptionHasOneWinner()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") ||
            settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a migrated disposable local learnable_exam_check_* database.");
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
        await using var db = new LearnAbleDbContext(options);
        var university = await db.Universities.FirstAsync();
        var user = new AppUser
        {
            UniversityId = university.UniversityId,
            Role = UserRole.Student,
            FullName = "Face ticket concurrency test",
            UserCode = Guid.NewGuid().ToString("N"),
            Email = Guid.NewGuid().ToString("N") + "@example.invalid"
        };
        db.Add(user); await db.SaveChangesAsync();
        try
        {
            var repo = new FaceSignInRepository(db);
            _ = await repo.CandidatesAsync(DateTimeOffset.UtcNow, 60, 1, "test-model", default);
            var hash = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            await repo.AddTicketAsync(new FaceSignInTicket
            {
                UserId = user.UserId,
                UniversityId = university.UniversityId,
                TicketHash = hash,
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(1),
                ModelVersion = "test-model"
            }, default);
            var outcomes = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            {
                await using var contender = new LearnAbleDbContext(options);
                return await new FaceSignInRepository(contender).ConsumeTicketAsync(hash, DateTimeOffset.UtcNow, default);
            }));
            Assert.Single(outcomes, consumed => consumed);
        }
        finally { await db.AppUsers.Where(u => u.UserId == user.UserId).ExecuteDeleteAsync(); }
    }
}
