using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamAssetCleanupWorkerTests
{
    [Fact]
    public async Task FailedS3DeleteRemainsQueuedAndCanRetry()
    {
        var row = new ExamAssetCleanup { Bucket = "bucket", ObjectKey = "exam/asset", Attempts = 0 };
        var repository = new Mock<IExamAssetCleanupRepository>();
        repository.Setup(x => x.DueAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([row]);
        var storage = new Mock<IExamObjectStorage>();
        storage.SetupSequence(x => x.DeleteAsync(row.Bucket, row.ObjectKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Storage unavailable"))
            .Returns(Task.CompletedTask);
        var services = new ServiceCollection().AddSingleton(repository.Object).AddSingleton(storage.Object).BuildServiceProvider();
        var worker = new ExamAssetCleanupWorker(services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, NullLogger<ExamAssetCleanupWorker>.Instance);

        await worker.ProcessAsync(default);
        repository.Verify(x => x.RetryAsync(row.Id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.CompleteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);

        await worker.ProcessAsync(default);
        repository.Verify(x => x.CompleteAsync(row.Id, It.IsAny<CancellationToken>()), Times.Once);
    }
}
