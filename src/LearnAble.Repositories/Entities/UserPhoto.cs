namespace LearnAble.BE.Repositories.Entities;

public sealed class UserPhoto
{
    public string? FaceCheck { get; set; }
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public Guid UploadId { get; set; }
    public AccountImportPhoto Upload { get; set; } = null!;
    public Guid Revision { get; set; } = Guid.NewGuid();
    public Guid UploadedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// A durable upload record also tracks manual uploads (BatchId is null).
// This lets cleanup recover from interrupted uploads, replacements and deletions.
public sealed class AccountImportPhoto
{
    public Guid PhotoId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public Guid? BatchId { get; set; }
    public AccountImportBatch? Batch { get; set; }
    public int? RowNumber { get; set; }
    public string Bucket { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string ContentSha256 { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
