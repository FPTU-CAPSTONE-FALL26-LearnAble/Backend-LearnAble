namespace LearnAble.BE.Repositories.Interfaces;

public record StoredExamObject(string Bucket, string Key, string VersionId);
public record ProtectedExamPackage(byte[] Ciphertext, string KeyId, byte[] WrappedDataKey);
public interface IExamPackageStorage
{
    Task<StoredExamObject> PutAsync(string bucket, string key, byte[] content, CancellationToken ct);
    Task<bool> ExistsAsync(StoredExamObject source, CancellationToken ct);
    Task<byte[]> GetSourceAsync(string bucket, string key, string? versionId, CancellationToken ct);
    Task<byte[]> GetAsync(StoredExamObject source, CancellationToken ct);
    Task<StoredExamObject> CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct, string? sourceVersionId = null);
    Task DeleteAsync(StoredExamObject source, CancellationToken ct);
    Task<string> GetReadUrlAsync(StoredExamObject source, DateTimeOffset expires, CancellationToken ct);
}
public interface IExamKeyProtector
{
    Task<(byte[] Plaintext, byte[] Wrapped, string KeyId)> GenerateAsync(string context, CancellationToken ct);
    Task<byte[]> UnwrapAsync(string keyId, byte[] wrapped, string context, CancellationToken ct);
}
public interface IExamPackageCipher
{
    Task<ProtectedExamPackage> EncryptAsync(byte[] plaintext, string context, CancellationToken ct);
    Task<byte[]> DecryptAsync(ProtectedExamPackage package, string context, CancellationToken ct);
}
