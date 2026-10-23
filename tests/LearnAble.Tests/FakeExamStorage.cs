using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
namespace LearnAble.BE.Tests;
public sealed class FakeExamStorage(FakeAudioStorage inner) : IExamObjectStorage
{
    public int Copies { get; private set; }
    public int? FailAtCopy { get; set; }
    public Action? AfterCopy { get; set; }
    public Task CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct)
    {
        Copies++; if (FailAtCopy == Copies || !inner.Objects.TryGetValue(sourceKey, out var bytes)) throw new FileStorageException();
        inner.Objects[key] = bytes.ToArray(); AfterCopy?.Invoke(); return Task.CompletedTask;
    }
    public Task DeleteAsync(string bucket, string key, CancellationToken ct) => inner.DeleteAsync(bucket, key, ct);
    public Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct) => inner.ExistsAsync(bucket, key, ct);
    public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiry, CancellationToken ct) => inner.GetReadUrlAsync(bucket, key, expiry, ct);
}
