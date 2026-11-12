using Amazon.S3;
using Amazon.S3.Model;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Exceptions;

namespace LearnAble.BE.Repositories.Storage;

/// <summary>Version-pinned private objects. Bucket policy must deny destructive changes to sealed versions.</summary>
public sealed class S3ExamPackageStorage : IExamPackageStorage
{
    public async Task<string> GetReadUrlAsync(StoredExamObject source, DateTimeOffset expires, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var client = new AmazonS3Client();
        try
        {
            return await client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
            {
                BucketName = source.Bucket,
                Key = source.Key,
                VersionId = Version(source.VersionId),
                Expires = expires.UtcDateTime,
                Protocol = Protocol.HTTPS,
                Verb = HttpVerb.GET
            });
        }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
    private static async Task Versioned(IAmazonS3 client, string bucket, CancellationToken ct)
    {
        var status = await client.GetBucketVersioningAsync(new GetBucketVersioningRequest { BucketName = bucket }, ct);
        if (status.VersioningConfig.Status != VersionStatus.Enabled) throw new FileStorageException();
    }
    private static string Version(string? id) => !string.IsNullOrWhiteSpace(id) && id != "null" ? id : throw new FileStorageException();
    public async Task<StoredExamObject> PutAsync(string bucket, string key, byte[] content, CancellationToken ct)
    {
        using var client = new AmazonS3Client();
        using var data = new MemoryStream(content, false);
        try
        {
            await Versioned(client, bucket, ct);
            // Never overwrite an existing package, even when a caller retries an upload.
            var result = await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = data,
                ContentType = "application/octet-stream",
                IfNoneMatch = "*"
            }, ct);
            return new(bucket, key, Version(result.VersionId));
        }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
    public async Task<bool> ExistsAsync(StoredExamObject source, CancellationToken ct)
    {
        using var client = new AmazonS3Client();
        try { await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = source.Bucket, Key = source.Key, VersionId = Version(source.VersionId) }, ct); return true; }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return false; }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
    public async Task<byte[]> GetSourceAsync(string bucket, string key, string? versionId, CancellationToken ct)
    {
        using var client = new AmazonS3Client();
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest { BucketName = bucket, Key = key, VersionId = versionId }, ct);
            if (response.ContentLength > 64 * 1024 * 1024) throw new FileStorageException();
            using var output = new MemoryStream(); var buffer = new byte[81920]; int count;
            while ((count = await response.ResponseStream.ReadAsync(buffer, ct)) > 0)
            { if (output.Length + count > 64 * 1024 * 1024) throw new FileStorageException(); await output.WriteAsync(buffer.AsMemory(0, count), ct); }
            return output.ToArray();
        }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
    public async Task<byte[]> GetAsync(StoredExamObject source, CancellationToken ct)
    {
        using var client = new AmazonS3Client();
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest { BucketName = source.Bucket, Key = source.Key, VersionId = Version(source.VersionId) }, ct);
            if (response.ContentLength > 16 * 1024 * 1024) throw new FileStorageException();
            using var output = new MemoryStream();
            await response.ResponseStream.CopyToAsync(output, ct);
            if (output.Length > 16 * 1024 * 1024) throw new FileStorageException();
            return output.ToArray();
        }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
    public async Task<StoredExamObject> CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct, string? sourceVersionId = null)
    {
        using var client = new AmazonS3Client();
        try
        {
            await Versioned(client, bucket, ct);
            var result = await client.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = sourceBucket,
                SourceKey = sourceKey,
                SourceVersionId = sourceVersionId,
                DestinationBucket = bucket,
                DestinationKey = key
            }, ct);
            return new(bucket, key, Version(result.VersionId));
        }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
    public async Task DeleteAsync(StoredExamObject source, CancellationToken ct)
    {
        using var client = new AmazonS3Client();
        try { await client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = source.Bucket, Key = source.Key, VersionId = Version(source.VersionId) }, ct); }
        catch (Amazon.Runtime.AmazonServiceException) { throw new FileStorageException(); }
        catch (Amazon.Runtime.AmazonClientException) { throw new FileStorageException(); }
    }
}
