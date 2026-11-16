namespace LearnAble.BE.Repositories.Entities;

public sealed class AssistantConversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public Guid StudentId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid? ActiveMaterialId { get; set; }
    public int? ActiveSlideNumber { get; set; }
    public string Language { get; set; } = "vi";
    public Guid Revision { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeletedAt { get; set; }
    public ICollection<AssistantMessage> Messages { get; set; } = new List<AssistantMessage>();
}
