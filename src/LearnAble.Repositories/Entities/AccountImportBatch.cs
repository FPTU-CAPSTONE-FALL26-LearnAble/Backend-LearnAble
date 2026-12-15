namespace LearnAble.BE.Repositories.Entities;

public sealed class AccountImportBatch
{
    public Guid BatchId { get; set; } = Guid.NewGuid();
    public int ProcessingAttempts { get; set; }
    public Guid UniversityId { get; set; }
    public Guid CreatedBy { get; set; }
    public long ActorSecurityVersion { get; set; }
    public string Role { get; set; } = "";
    public string Status { get; set; } = "Preview";
    public Guid Revision { get; set; } = Guid.NewGuid();
    public string SourceHash { get; set; } = "";
    public string? EncryptedRows { get; set; }
    public int TotalRows { get; set; }
    public int ErrorRows { get; set; }
    public string? FailureCode { get; set; }
    public Guid? OperationId { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? CommittedAt { get; set; }
    public string? CredentialsCiphertext { get; set; }
    public DateTimeOffset? CredentialsExpiresAt { get; set; }
    public DateTimeOffset? CredentialsConsumedAt { get; set; }
    public ICollection<AccountImportPhoto> Photos { get; set; } = new List<AccountImportPhoto>();
    public ICollection<AccountImportRow> Rows { get; set; } = new List<AccountImportRow>();
}
public sealed class AccountImportRow
{
    public Guid RowId { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public int RowNumber { get; set; }
    public string Status { get; set; } = "Preview";
    public string ErrorsJson { get; set; } = "[]";
    public Guid? UserId { get; set; }
    public AccountImportBatch Batch { get; set; } = null!;
}
