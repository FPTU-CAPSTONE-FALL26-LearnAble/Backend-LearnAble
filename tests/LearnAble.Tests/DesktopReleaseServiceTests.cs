using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class DesktopReleaseServiceTests
{
    private static (DesktopReleaseService Service, Mock<IDesktopReleaseRepository> Repository,
        Mock<IDesktopReleaseStorage> Storage, List<DesktopRelease> Rows) Create()
    {
        var rows = new List<DesktopRelease>();
        var repository = new Mock<IDesktopReleaseRepository>();
        repository.Setup(x => x.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => rows.ToList());
        repository.Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => rows.SingleOrDefault(x => x.DesktopReleaseId == id));
        repository.Setup(x => x.PublishedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string platform, CancellationToken _) => rows.SingleOrDefault(x => x.Platform == platform && x.IsPublished));
        repository.Setup(x => x.VersionExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string platform, string version, CancellationToken _) => rows.Any(x => x.Platform == platform && x.Version == version));
        repository.Setup(x => x.Add(It.IsAny<DesktopRelease>())).Callback<DesktopRelease>(rows.Add);
        var storage = new Mock<IDesktopReleaseStorage>();
        storage.Setup(x => x.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://example.invalid/download");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DesktopReleases:Bucket"] = "test-bucket" }).Build();
        return (new DesktopReleaseService(repository.Object, storage.Object, config, TimeProvider.System), repository, storage, rows);
    }

    [Fact]
    public async Task UploadStaysDraftAndPublishedVersionIsDownloadable()
    {
        var (service, _, storage, _) = Create();
        var bytes = new byte[] { 1, 2, 3 };
        var draft = await service.UploadAsync("Windows", "1.2.3", "LearnAble.exe", "First release", true,
            new MemoryStream(bytes), bytes.Length, Guid.NewGuid(), default);
        Assert.False(draft.IsPublished);
        await Assert.ThrowsAnyAsync<Exception>(() => service.DownloadAsync(draft.Id, default));
        var live = await service.PublishAsync(draft.Id, default);
        Assert.True(live.IsPublished);
        Assert.True((await service.CheckAsync("Windows", "1.2.2", default)).UpdateRequired);
        Assert.False((await service.CheckAsync("Windows", "1.2.3", default)).UpdateAvailable);
        Assert.Equal("https://example.invalid/download", (await service.DownloadAsync(draft.Id, default)).Url);
        storage.Verify(x => x.UploadAsync("test-bucket", It.Is<string>(key => key.Contains(draft.Id.ToString())),
            It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PublishingAnotherVersionMakesPreviousVersionUnavailable()
    {
        var (service, _, _, _) = Create();
        var first = await service.UploadAsync("Windows", "1.0.0", "app.exe", "", false, new MemoryStream([1]), 1, Guid.NewGuid(), default);
        var second = await service.UploadAsync("Windows", "1.1.0", "app.exe", "", false, new MemoryStream([2]), 1, Guid.NewGuid(), default);
        await service.PublishAsync(first.Id, default);
        await service.PublishAsync(second.Id, default);
        Assert.Equal(second.Id, (await service.LatestAsync("Windows", default))!.Id);
        await Assert.ThrowsAnyAsync<Exception>(() => service.DownloadAsync(first.Id, default));
        await service.PublishAsync(first.Id, default);
        Assert.Equal(first.Id, (await service.LatestAsync("Windows", default))!.Id);
        Assert.True((await service.CheckAsync("Windows", "1.1.0", default)).UpdateAvailable);
    }

    [Fact]
    public async Task DuplicateVersionIsRejectedBeforeStorageUpload()
    {
        var (service, _, storage, _) = Create();
        await service.UploadAsync("Windows", "1.0.0", "app.exe", "", false, new MemoryStream([1]), 1, Guid.NewGuid(), default);
        await Assert.ThrowsAnyAsync<Exception>(() => service.UploadAsync("Windows", "1.0.0", "app.exe", "", false,
            new MemoryStream([2]), 1, Guid.NewGuid(), default));
        storage.Verify(x => x.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("bad", "app.exe")]
    [InlineData("1.2.3", "app.txt")]
    [InlineData("1.2.3", "../app.exe")]
    public async Task InvalidUploadIsRejected(string version, string name)
    {
        var (service, _, storage, _) = Create();
        await Assert.ThrowsAnyAsync<Exception>(() => service.UploadAsync("Windows", version, name, "", false,
            new MemoryStream([1]), 1, Guid.NewGuid(), default));
        storage.Verify(x => x.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
