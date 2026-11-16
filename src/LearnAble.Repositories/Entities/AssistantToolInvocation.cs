namespace LearnAble.BE.Repositories.Entities;

public sealed class AssistantToolInvocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MessageId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public bool Success { get; set; }
    public int ResultCount { get; set; }
    public string? SanitizedErrorCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public AssistantMessage Message { get; set; } = null!;
}
