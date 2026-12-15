using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AccountImportMessagingTests
{
    [Fact]
    public async Task OutboxClaimRetryAndDuplicateDeliveryPreserveBatchOwnership()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var now = DateTimeOffset.UtcNow;
        var batch = new AccountImportBatch { Status = "Queued", CreatedAt = now, ExpiresAt = now.AddHours(1), EncryptedRows = "protected", Role = "Student", SourceHash = "test" };
        await using (var db = new LearnAbleDbContext(options)) { db.Add(batch); await db.SaveChangesAsync(); }
        await using var repository = new AccountImportRepository(options);
        var dispatch = Assert.Single(await repository.DispatchesAsync(now, default));
        await repository.MarkPublishedAsync(dispatch.MessageId, dispatch.Attempts, now, default);
        var claimed = await repository.ClaimBatchAsync(batch.BatchId, now, default);
        Assert.NotNull(claimed);
        Assert.Null(await repository.ClaimBatchAsync(batch.BatchId, now, default));
        await repository.RetryAsync(batch.BatchId, claimed.LeaseId!.Value, now, default);
        // A publisher confirmation from the old attempt must not suppress the retry.
        await repository.MarkPublishedAsync(dispatch.MessageId, 0, now, default);
        Assert.Empty(await repository.DispatchesAsync(now, default));
        Assert.Single(await repository.DispatchesAsync(now.AddSeconds(16), default));
        for (var attempt = 2; attempt <= 4; attempt++)
        {
            claimed = await repository.ClaimBatchAsync(batch.BatchId, now.AddMinutes(attempt * 6), default);
            Assert.NotNull(claimed);
            await repository.RetryAsync(batch.BatchId, claimed.LeaseId!.Value, now.AddMinutes(attempt * 6), default);
        }
        var dead = Assert.Single(await repository.DispatchesAsync(now.AddMinutes(25), default));
        Assert.True(dead.DeadLetter);
        Assert.Null(await repository.ClaimBatchAsync(batch.BatchId, now.AddMinutes(25), default));
    }
}
