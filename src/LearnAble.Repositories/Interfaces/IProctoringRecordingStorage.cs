namespace LearnAble.BE.Repositories.Interfaces;

public sealed record ProctoringStoredObject(string Bucket, string Key, string? VersionId = null);
public sealed record ProctoringUploadTicket(string Url, string Method, Dictionary<string, string> RequiredHeaders, bool RequiresAuthentication);

public sealed class ProctoringObjectDownload : IDisposable
{
    private readonly IDisposable? _owner;
    public Stream Content { get; }
    public long SizeBytes { get; }
    public string ContentType { get; }
    public string? VersionId { get; }
    public string ETag { get; }

    public ProctoringObjectDownload(Stream content, long sizeBytes, string contentType, string? versionId, string etag, IDisposable? owner = null)
    {
        Content = content;
        SizeBytes = sizeBytes;
        ContentType = contentType;
        VersionId = versionId;
        ETag = etag;
        _owner = owner;
    }

    public void Dispose()
    {
        Content.Dispose();
        _owner?.Dispose();
    }
}

public interface IProctoringRecordingStorage
{
    bool IsLocal { get; }
    Task<ProctoringUploadTicket> CreateUploadTicketAsync(ProctoringStoredObject target, long sizeBytes, string sha256,
        DateTimeOffset expiresAt, string localUploadPath, CancellationToken cancellationToken);
    Task<ProctoringObjectDownload?> OpenAsync(ProctoringStoredObject source, CancellationToken cancellationToken);
    Task<ProctoringStoredObject> PromoteAsync(ProctoringStoredObject source, string etag, string targetKey, CancellationToken cancellationToken);
    Task<string> GetReadUrlAsync(ProctoringStoredObject source, DateTimeOffset expiresAt, string localReadPath, CancellationToken cancellationToken);
    Task DeleteAllVersionsAsync(ProctoringStoredObject source, CancellationToken cancellationToken);
    Task UploadLocalAsync(ProctoringStoredObject target, Stream input, long expectedSize, string sha256, CancellationToken cancellationToken);
}
