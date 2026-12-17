namespace LearnAble.BE.Repositories.Entities;

public sealed class ResultReleaseEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    public Guid ReleaseRevision { get; set; }
    public Guid ReleasedBy { get; set; }
    public DateTimeOffset ReleasedAt { get; set; }
    public string Name { get; set; } = "";
}

public sealed class ResultReleaseDelivery
{
    public Guid DeliveryId { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public ResultReleaseEvent Event { get; set; } = null!;
    public Guid StudentId { get; set; }
    public string Channel { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public int Attempts { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public DateTimeOffset AvailableAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? FailureCode { get; set; }
    public string? ProviderMessageId { get; set; }
}
