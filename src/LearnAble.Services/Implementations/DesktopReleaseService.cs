using System.Security.Cryptography;
using System.Text.RegularExpressions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Configuration;

namespace LearnAble.BE.Services.Implementations;

public sealed class DesktopReleaseService(IDesktopReleaseRepository repository, IDesktopReleaseStorage storage,
    IConfiguration configuration, TimeProvider clock) : IDesktopReleaseService
{
    private static DesktopReleaseDto Map(DesktopRelease x) => new(x.DesktopReleaseId, x.Platform, x.Version,
        x.FileName, x.SizeBytes, x.Sha256, x.ReleaseNotes, x.IsRequired, x.IsPublished, x.CreatedAt, x.PublishedAt);
    private static void Require(bool condition, string message, ExamError error = ExamError.InvalidRequest)
    {
        if (!condition) throw new ExamAuthoringException(error, message);
    }
    private static string Platform(string value)
    {
        Require(value.Equals("Windows", StringComparison.OrdinalIgnoreCase), "Only Windows releases are supported.");
        return "Windows";
    }
    private static System.Version ParseVersion(string value)
    {
        Require(Regex.IsMatch(value ?? "", @"^\d+\.\d+\.\d+$") && System.Version.TryParse(value, out _),
            "Version must use major.minor.patch.");
        return System.Version.Parse(value);
    }
    public async Task<IReadOnlyList<DesktopReleaseDto>> ListAsync(CancellationToken ct) =>
        (await repository.ListAsync(ct)).Select(Map).ToList();
    public async Task<DesktopReleaseDto?> LatestAsync(string platform, CancellationToken ct)
    {
        var release = await repository.PublishedAsync(Platform(platform), ct);
        return release is null ? null : Map(release);
    }
    public async Task<DesktopDownloadDto> DownloadAsync(Guid id, CancellationToken ct)
    {
        var release = await repository.FindAsync(id, ct);
        Require(release?.IsPublished == true, "Published release not found.", ExamError.NotFound);
        var expires = clock.GetUtcNow().AddMinutes(10);
        return new(await storage.GetReadUrlAsync(release!.Bucket, release.ObjectKey, expires, ct), expires,
            release.FileName, release.Sha256);
    }
    public async Task<DesktopVersionCheckDto> CheckAsync(string platform, string version, CancellationToken ct)
    {
        var current = ParseVersion(version);
        var latest = await LatestAsync(platform, ct);
        // A rollback can make an older version the required current release.
        var available = latest is not null && ParseVersion(latest.Version).CompareTo(current) != 0;
        return new(available, available && latest!.IsRequired, latest);
    }
    public async Task<DesktopReleaseDto> UploadAsync(string platform, string version, string fileName, string notes,
        bool isRequired, Stream content, long length, Guid actorId, CancellationToken ct)
    {
        platform = Platform(platform); ParseVersion(version);
        Require(fileName == Path.GetFileName(fileName ?? ""), "File name must not contain a path.");
        Require(Regex.IsMatch(fileName, @"^[\w.\-]{1,255}$") &&
            new[] { ".exe", ".msi", ".msix", ".zip" }.Contains(Path.GetExtension(fileName).ToLowerInvariant()),
            "Use a Windows installer or ZIP with a safe file name.");
        Require(length is > 0 and <= 536870912, "File must be at most 512 MB.");
        Require(notes?.Length <= 4000, "Release notes are too long.");
        Require(!await repository.VersionExistsAsync(platform, version, ct), "Version already exists.", ExamError.Conflict);
        var bucket = configuration["DesktopReleases:Bucket"] ?? configuration["AWS_S3_BUCKET"];
        Require(!string.IsNullOrWhiteSpace(bucket), "Desktop release bucket is not configured.", ExamError.Conflict);
        var id = Guid.NewGuid();
        var key = $"desktop-releases/windows/{id:D}/{fileName}";
        var path = Path.GetTempFileName();
        try
        {
            await using var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous);
            await content.CopyToAsync(file, ct);
            Require(file.Length == length, "Uploaded file length does not match the request.");
            file.Position = 0;
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(file, ct)).ToLowerInvariant();
            file.Position = 0;
            await storage.UploadAsync(bucket!, key, file, ct);
            var release = new DesktopRelease { DesktopReleaseId = id, Platform = platform, Version = version,
                FileName = fileName, Bucket = bucket!, ObjectKey = key, SizeBytes = length, Sha256 = hash,
                ReleaseNotes = notes ?? "", IsRequired = isRequired, CreatedAt = clock.GetUtcNow(), CreatedBy = actorId };
            try { repository.Add(release); await repository.SaveAsync(ct); }
            catch { await storage.DeleteAsync(bucket!, key, ct); throw; }
            return Map(release);
        }
        finally { File.Delete(path); }
    }
    public async Task<DesktopReleaseDto> PublishAsync(Guid id, CancellationToken ct)
    {
        await using var transaction = await repository.BeginAsync(ct);
        var release = await repository.FindAsync(id, ct);
        Require(release is not null, "Release not found.", ExamError.NotFound);
        if (!release!.IsPublished)
        {
            var current = await repository.PublishedAsync(release.Platform, ct);
            if (current is not null) { var tracked = await repository.FindAsync(current.DesktopReleaseId, ct); tracked!.IsPublished = false; }
            release.IsPublished = true;
            release.PublishedAt = clock.GetUtcNow();
            await repository.SaveAsync(ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(release);
    }
}
