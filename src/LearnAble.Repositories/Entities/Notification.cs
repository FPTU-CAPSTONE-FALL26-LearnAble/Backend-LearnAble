using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class Notification
{
    public Guid NotificationId { get; set; } = Guid.NewGuid();
    public Guid? UniversityId { get; set; }
    public Guid? CreatedBy { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public NotificationType NotificationType { get; set; }
    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public string? ActionUrl { get; set; }
    public string AudienceConfig { get; set; } = "{}";
    public string? DeduplicationKey { get; set; }
    public NotificationStatus Status { get; set; } = NotificationStatus.Draft;
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
