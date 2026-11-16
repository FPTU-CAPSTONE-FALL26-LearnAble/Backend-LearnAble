namespace LearnAble.BE.Repositories.Entities;

public sealed class AssistantMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
    public string Status { get; set; } = "completed";
    public string EvidenceStatus { get; set; } = "insufficient";
    public string SearchMode { get; set; } = "auto";
    public bool UsedWebSearch { get; set; }
    public string? Model { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public AssistantConversation Conversation { get; set; } = null!;
    public ICollection<AssistantCitation> Citations { get; set; } = new List<AssistantCitation>();
    public ICollection<AssistantToolInvocation> Tools { get; set; } = new List<AssistantToolInvocation>();
}
