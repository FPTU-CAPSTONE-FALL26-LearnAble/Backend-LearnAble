using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LocalObjectStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "learnable-local-storage-" + Guid.NewGuid().ToString("N"));
    private readonly LocalObjectStorage _storage;

    public LocalObjectStorageTests()
    {
        _storage = new LocalObjectStorage(Options.Create(new LocalStorageSettings { RootPath = _root }), NullLogger<LocalObjectStorage>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public async Task UploadExistsCopyReadUrlAndDeleteWorkOnDisk()
    {
        await _storage.UploadAsync("bucket", "audio/tts/abc.wav", new MemoryStream(new byte[] { 1, 2, 3 }), "audio/wav", CancellationToken.None);

        Assert.True(await _storage.ExistsAsync("bucket", "audio/tts/abc.wav", CancellationToken.None));
        await _storage.CopyAsync("bucket", "audio/tts/abc.wav", "bucket", "exam/u/p/q/question/copy.wav", CancellationToken.None);
        var url = await _storage.GetReadUrlAsync("bucket", "exam/u/p/q/question/copy.wav", DateTimeOffset.UtcNow.AddMinutes(5), CancellationToken.None);
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(new Uri(url).LocalPath));

        await _storage.DeleteAsync("bucket", "audio/tts/abc.wav", CancellationToken.None);
        await _storage.DeleteAsync("bucket", "audio/tts/abc.wav", CancellationToken.None);
        Assert.False(await _storage.ExistsAsync("bucket", "audio/tts/abc.wav", CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20971521)]
    public async Task Document_reads_reject_empty_or_oversized_objects(int bytes)
    {
        await _storage.UploadAsync("bucket", "material/file.pdf", new MemoryStream(new byte[bytes]), "application/pdf", default);
        await Assert.ThrowsAsync<FileStorageException>(() => _storage.ReadDocumentAsync("bucket", "material/file.pdf", default));
    }

    [Fact]
    public async Task Document_reads_return_original_bytes_and_preserve_path_checks()
    {
        var pdf = LearningMaterialServiceTests.Pdf("Stored PDF fixture.");
        await _storage.UploadAsync("bucket", "material/file.pdf", new MemoryStream(pdf), "application/pdf", default);
        Assert.Equal(pdf, await _storage.ReadDocumentAsync("bucket", "material/file.pdf", default));
        await Assert.ThrowsAsync<FileStorageException>(() => _storage.ReadDocumentAsync("bucket", "../escape.pdf", default));
        await Assert.ThrowsAsync<FileStorageException>(() => _storage.ReadDocumentAsync("bucket", "missing.pdf", default));
    }

    [Theory]
    [InlineData("bucket", "../escape.wav")]
    [InlineData("..", "escape.wav")]
    [InlineData("bucket", "a/../../escape.wav")]
    [InlineData("bucket", "")]
    public async Task KeysCannotEscapeTheRoot(string bucket, string key)
    {
        await Assert.ThrowsAsync<FileStorageException>(() =>
            _storage.UploadAsync(bucket, key, new MemoryStream(new byte[] { 1 }), "audio/wav", CancellationToken.None));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(_root)!, "escape.wav")));
    }
}
