namespace LearnAble.BE.Repositories.Entities;

public sealed class AssistantCitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MessageId { get; set; }
    public string SourceId { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? MaterialId { get; set; }
    public Guid? ChunkId { get; set; }
    public Guid? DocumentVersion { get; set; }
    public int? PageNumber { get; set; }
    public int? SlideNumber { get; set; }
    public string Url { get; set; } = string.Empty;
    public DateTimeOffset? RetrievedAt { get; set; }
    public AssistantMessage Message { get; set; } = null!;
}
