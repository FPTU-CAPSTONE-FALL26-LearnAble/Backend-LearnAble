namespace LearnAble.BE.Repositories.Entities;

public sealed class DesktopRelease
{
    public Guid DesktopReleaseId { get; set; } = Guid.NewGuid();
    public string Platform { get; set; } = "Windows";
    public string Version { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Bucket { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public string ReleaseNotes { get; set; } = "";
    public bool IsRequired { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public Guid CreatedBy { get; set; }
}
