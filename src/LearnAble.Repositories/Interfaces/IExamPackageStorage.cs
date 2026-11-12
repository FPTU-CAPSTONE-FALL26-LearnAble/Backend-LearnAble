namespace LearnAble.BE.Repositories.Interfaces;
public record StoredExamObject(string Bucket, string Key, string VersionId);
public record ProtectedExamPackage(byte[] Ciphertext, string KeyId, byte[] WrappedDataKey);
public interface IExamPackageStorage
{
    Task<StoredExamObject> PutAsync(
        string bucket,
        string key,
        byte[] content,
        CancellationToken cancellationToken
    );
    Task<bool> ExistsAsync(StoredExamObject source, CancellationToken cancellationToken);
    Task<byte[]> GetAsync(StoredExamObject source, CancellationToken cancellationToken);
    Task<StoredExamObject> CopyAsync(
        string sourceBucket,
        string sourceKey,
        string bucket,
        string key,
        CancellationToken cancellationToken,
        string? sourceVersionId = null
    );
    Task DeleteAsync(StoredExamObject source, CancellationToken cancellationToken);
    Task<string> GetReadUrlAsync(StoredExamObject source, DateTimeOffset expires, CancellationToken cancellationToken);
}
