using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Repositories.Storage;

public sealed class S3ProctoringRecordingStorage : IProctoringRecordingStorage, IDisposable
{
    private readonly Lazy<IAmazonS3> _client;
    private readonly ILogger<S3ProctoringRecordingStorage> _logger;
    public bool IsLocal => false;

    public S3ProctoringRecordingStorage(IOptions<ProctoringStorageSettings> settings,
        ILogger<S3ProctoringRecordingStorage> logger, IAmazonS3? client = null)
    {
        _logger = logger;
        _client = new Lazy<IAmazonS3>(() => client ?? new AmazonS3Client(new AmazonS3Config
        {
            RegionEndpoint = RegionEndpoint.GetBySystemName(settings.Value.Region),
            Timeout = TimeSpan.FromSeconds(30)
        }));
    }

    public async Task<ProctoringUploadTicket> CreateUploadTicketAsync(ProctoringStoredObject target, long sizeBytes, string sha256,
        DateTimeOffset expiresAt, string localUploadPath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var checksum = Convert.ToBase64String(Convert.FromHexString(sha256));
            var request = new GetPreSignedUrlRequest
            {
                BucketName = target.Bucket,
                Key = target.Key,
                Verb = HttpVerb.PUT,
                Protocol = Protocol.HTTPS,
                Expires = expiresAt.UtcDateTime
            };
            request.Headers.ContentType = "video/mp4";
            request.Headers["Content-Length"] = sizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture);
            request.Headers["x-amz-checksum-sha256"] = checksum;
            var url = await _client.Value.GetPreSignedURLAsync(request);
            return new ProctoringUploadTicket(url, "PUT", new Dictionary<string, string>
            {
                ["Content-Type"] = "video/mp4",
                ["Content-Length"] = sizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["x-amz-checksum-sha256"] = checksum
            }, false);
        }
        catch (Exception exception) when (exception is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(exception);
        }
    }

    public async Task<ProctoringObjectDownload?> OpenAsync(ProctoringStoredObject source, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _client.Value.GetObjectAsync(new GetObjectRequest
            {
                BucketName = source.Bucket,
                Key = source.Key,
                VersionId = NormalizeVersion(source.VersionId)
            }, cancellationToken);
            return new ProctoringObjectDownload(response.ResponseStream, response.ContentLength,
                response.Headers.ContentType ?? "application/octet-stream", response.VersionId, response.ETag, response);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        catch (Exception exception) when (exception is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(exception);
        }
    }

    public async Task<ProctoringStoredObject> PromoteAsync(ProctoringStoredObject source, string etag, string targetKey, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _client.Value.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = source.Bucket,
                SourceKey = source.Key,
                SourceVersionId = NormalizeVersion(source.VersionId),
                ETagToMatch = etag,
                DestinationBucket = source.Bucket,
                DestinationKey = targetKey
            }, cancellationToken);
            return new ProctoringStoredObject(source.Bucket, targetKey, NormalizeVersion(response.VersionId));
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            throw new FileStorageException();
        }
        catch (Exception exception) when (exception is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(exception);
        }
    }

    public async Task<string> GetReadUrlAsync(ProctoringStoredObject source, DateTimeOffset expiresAt, string localReadPath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return await _client.Value.GetPreSignedURLAsync(new GetPreSignedUrlRequest
            {
                BucketName = source.Bucket,
                Key = source.Key,
                VersionId = NormalizeVersion(source.VersionId),
                Verb = HttpVerb.GET,
                Protocol = Protocol.HTTPS,
                Expires = expiresAt.UtcDateTime
            });
        }
        catch (Exception exception) when (exception is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(exception);
        }
    }

    public async Task DeleteAllVersionsAsync(ProctoringStoredObject source, CancellationToken cancellationToken)
    {
        try
        {
            // Exact-key filtering is essential: a segment key must never delete another segment with the same prefix.
            string? keyMarker = null;
            string? versionMarker = null;
            do
            {
                var page = await _client.Value.ListVersionsAsync(new ListVersionsRequest
                {
                    BucketName = source.Bucket,
                    Prefix = source.Key,
                    KeyMarker = keyMarker,
                    VersionIdMarker = versionMarker
                }, cancellationToken);
                foreach (var version in page.Versions ?? [])
                {
                    if (version.Key == source.Key)
                    {
                        await _client.Value.DeleteObjectAsync(new DeleteObjectRequest
                        {
                            BucketName = source.Bucket,
                            Key = source.Key,
                            VersionId = version.VersionId
                        }, cancellationToken);
                    }
                }
                keyMarker = page.IsTruncated == true ? page.NextKeyMarker : null;
                versionMarker = page.NextVersionIdMarker;
            }
            while (keyMarker is not null);
        }
        catch (Exception exception) when (exception is AmazonServiceException or AmazonClientException)
        {
            throw Unavailable(exception);
        }
    }

    public Task UploadLocalAsync(ProctoringStoredObject target, Stream input, long expectedSize, string sha256, CancellationToken cancellationToken)
    {
        throw new FileStorageException();
    }

    private static string? NormalizeVersion(string? version)
    {
        return string.IsNullOrWhiteSpace(version) || version == "null" ? null : version;
    }

    private FileStorageException Unavailable(Exception exception)
    {
        _logger.LogWarning("Proctoring storage failed ({ErrorType}).", exception.GetType().Name);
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
