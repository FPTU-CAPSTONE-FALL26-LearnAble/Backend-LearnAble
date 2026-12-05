namespace LearnAble.BE.Repositories.Entities;

public sealed class CredentialEmail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public long SecurityVersion { get; set; }
    public string Recipient { get; set; } = "";
    public string Kind { get; set; } = "AccountCreated";
    public string? EncryptedPayload { get; set; }
    public string Status { get; set; } = "Pending";
    public int Attempts { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? ProviderMessageId { get; set; }
}

