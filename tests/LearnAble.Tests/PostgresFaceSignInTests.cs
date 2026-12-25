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
    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") ||
            settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a migrated disposable local learnable_exam_check_* database.");
        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
    }

    [PostgresExamFact]
    public async Task CandidateQueryTranslatesAndConcurrentTicketConsumptionHasOneWinner()
    {
        var options = Options();
        await using var db = new LearnAbleDbContext(options);
        var university = await db.Universities.FirstAsync();
        var user = new AppUser
        {
            UniversityId = university.UniversityId,
            Role = UserRole.Student,
            FullName = "Face ticket concurrency test",
            UserCode = Guid.NewGuid().ToString("N")[..18],
            Email = Guid.NewGuid().ToString("N") + "@example.invalid"
        };
        db.Add(user); await db.SaveChangesAsync();
        try
        {
            var repo = new FaceSignInRepository(db);
            _ = await repo.CandidatesAsync(DateTimeOffset.UtcNow, 60, 1, "test-model", default);
            _ = await repo.CandidatesAsync(DateTimeOffset.UtcNow, 60, 1, "test-model", default, "Web");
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

    [PostgresExamFact]
    public async Task MissingConsentWorkerQueriesStoreAndPurgeRunOnPostgres()
    {
        var options = Options();
        await using var db = new LearnAbleDbContext(options);
        var university = await db.Universities.FirstAsync(u => u.Status == UniversityStatus.Active);
        var user = new AppUser
        {
            UniversityId = university.UniversityId, Role = UserRole.Student, FullName = "Default face preference test",
            UserCode = Guid.NewGuid().ToString("N")[..18], Email = Guid.NewGuid().ToString("N") + "@example.invalid"
        };
        db.Add(user); await db.SaveChangesAsync();
        var upload = new AccountImportPhoto { UniversityId = university.UniversityId, Bucket = "test", ObjectKey = "test.jpg", Status = "Attached" };
        var photo = new UserPhoto { UserId = user.UserId, Upload = upload, UploadedBy = user.UserId };
        try
        {
            db.Add(photo); await db.SaveChangesAsync();
            var now = DateTimeOffset.UtcNow;
            var repo = new FaceEmbeddingRepository(options);
            _ = await repo.PendingAsync("test-model", 999, now, default);
            var work = new LearnAble.BE.Repositories.Interfaces.FaceEmbeddingWork(user.UserId, university.UniversityId,
                photo.Revision, Guid.Empty, upload.Bucket, upload.ObjectKey);
            Assert.True(await repo.StoreAsync(work, "test-model", "test-ciphertext", now, default));
            await repo.PurgeAsync(now, 30, default);
            Assert.Equal(Guid.Empty, (await db.Set<FaceEmbedding>().AsNoTracking().SingleAsync(v => v.UserId == user.UserId)).ConsentRevision);
            Assert.DoesNotContain(await repo.PendingAsync("test-model", 1, now, default), item => item.UserId == user.UserId);
            var faces = new FaceSignInRepository(db);
            var candidate = Assert.Single((await faces.CandidatesAsync(now, 60, 1, "test-model", default, "Web")).Where(c => c.UserId == user.UserId));
            var ticket = new FaceSignInTicket
            {
                TicketHash = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                UserId = user.UserId, UniversityId = university.UniversityId, PhotoRevision = photo.Revision,
                ConsentRevision = Guid.Empty, ModelVersion = "test-model", ExpiresAt = now.AddMinutes(1), Purpose = "Web"
            };
            await faces.AddTicketAsync(ticket, default);
            Assert.Equal("Web", (await faces.TicketAsync(ticket.TicketHash, default))!.Purpose);
            Assert.True(await faces.EligibleAsync(ticket, now, 60, "test-model", default));
            ticket.Purpose = "Exam";
            Assert.False(await faces.EligibleAsync(ticket, now, 60, "test-model", default));
            Assert.True(await faces.MarkCorruptAsync(candidate, "test-model", now, default));
            Assert.False(await faces.MarkCorruptAsync(candidate, "test-model", now, default));
            Assert.True(await repo.StoreAsync(work, "test-model", "replacement", now, default));
            // A newly inserted opt-out removes data even though no consent existed before.
            db.Add(new FaceSignInConsent { UserId = user.UserId, UniversityId = university.UniversityId, Enabled = false });
            await db.SaveChangesAsync();
            Assert.False(await db.Set<FaceEmbedding>().AnyAsync(v => v.UserId == user.UserId));
            Assert.False(await repo.StoreAsync(work, "test-model", "obsolete", now, default));
        }
        finally
        {
            await db.Set<UserPhoto>().Where(p => p.UserId == user.UserId).ExecuteDeleteAsync();
            await db.Set<AccountImportPhoto>().Where(p => p.PhotoId == upload.PhotoId).ExecuteDeleteAsync();
            await db.AppUsers.Where(u => u.UserId == user.UserId).ExecuteDeleteAsync();
        }
    }
}
