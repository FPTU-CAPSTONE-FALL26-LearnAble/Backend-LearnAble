namespace LearnAble.BE.Services.Interfaces;

public sealed record DesktopReleaseDto(Guid Id, string Platform, string Version, string FileName, long SizeBytes,
    string Sha256, string ReleaseNotes, bool IsRequired, bool IsPublished, DateTimeOffset CreatedAt, DateTimeOffset? PublishedAt);
public sealed record DesktopDownloadDto(string Url, DateTimeOffset ExpiresAt, string FileName, string Sha256);
public sealed record DesktopVersionCheckDto(bool UpdateAvailable, bool UpdateRequired, DesktopReleaseDto? Latest);

public interface IDesktopReleaseService
{
    Task<IReadOnlyList<DesktopReleaseDto>> ListAsync(CancellationToken ct);
    Task<DesktopReleaseDto?> LatestAsync(string platform, CancellationToken ct);
    Task<DesktopDownloadDto> DownloadAsync(Guid id, CancellationToken ct);
    Task<DesktopVersionCheckDto> CheckAsync(string platform, string version, CancellationToken ct);
    Task<DesktopReleaseDto> UploadAsync(string platform, string version, string fileName, string notes,
        bool isRequired, Stream content, long length, Guid actorId, CancellationToken ct);
    Task<DesktopReleaseDto> PublishAsync(Guid id, CancellationToken ct);
}
