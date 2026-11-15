using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;

public sealed class S3ObjectStorage : LearnAble.BE.Repositories.Interfaces.IExamObjectStorage, IAudioObjectStorage, IQuestionImageStorage, LearnAble.BE.Repositories.Interfaces.IMaterialObjectStorage, IDisposable
{
    private readonly Lazy<IAmazonS3> _client;
    private readonly ILogger<S3ObjectStorage> _logger;

    public S3ObjectStorage(IOptions<S3StorageSettings> settings, ILogger<S3ObjectStorage> logger)
    {
        _logger = logger;
        _client = new Lazy<IAmazonS3>(() => new AmazonS3Client(new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(settings.Value.Region), Timeout = TimeSpan.FromSeconds(30) }));
    }

    public Task UploadAsync(string bucket, string key, Stream data, CancellationToken ct)
    {
        return UploadAsync(bucket, key, data, "audio/mpeg", ct);
    }

    public async Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct)
    {
        try
        {
            await _client.Value.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = key, InputStream = data, ContentType = contentType, AutoCloseStream = false }, ct);
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(ex);
        }
    }

    public async Task CopyAsync(string sourceBucket, string sourceKey, string bucket, string key, CancellationToken ct)
    {
        try
        {
            await _client.Value.CopyObjectAsync(new CopyObjectRequest { SourceBucket = sourceBucket, SourceKey = sourceKey, DestinationBucket = bucket, DestinationKey = key }, ct);
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(ex);
        }
    }

    public async Task DeleteAsync(string bucket, string key, CancellationToken ct)
    {
        try
        {
            await _client.Value.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = key }, ct);
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(ex);
        }
    }

    public async Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct)
    {
        try
        {
            await _client.Value.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = bucket, Key = key }, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(ex);
        }
    }

    public async Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return await _client.Value.GetPreSignedURLAsync(new GetPreSignedUrlRequest { BucketName = bucket, Key = key, Verb = HttpVerb.GET, Expires = expiresAt.UtcDateTime, Protocol = Protocol.HTTPS });
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(ex);
        }
    }

    private FileStorageException Unavailable(Exception exception)
    {
        // Do not log credentials, signed URLs, or SDK request bodies.
        _logger.LogWarning("S3 storage operation failed ({ErrorType}).", exception.GetType().Name);
        return new FileStorageException();
    }

    public void Dispose()
    {
        if (_client.IsValueCreated)
        {
            _client.Value.Dispose();
        }
    }
}
