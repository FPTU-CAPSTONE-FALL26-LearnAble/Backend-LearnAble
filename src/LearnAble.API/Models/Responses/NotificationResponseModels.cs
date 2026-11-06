using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record NotificationAudienceResponseModel(NotificationAudienceType Type, List<Guid> UserIds, List<UserRole> Roles);
public sealed record NotificationResponseModel(Guid NotificationId, Guid? UniversityId, Guid? CreatedBy, string Title, string Content,
    NotificationType NotificationType, string? ActionUrl, string? RelatedEntityType, Guid? RelatedEntityId,
    NotificationAudienceResponseModel Audience, NotificationStatus Status, DateTimeOffset? PublishedAt, DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid Revision);
public sealed record NotificationRecipientResponseModel(Guid UserId, string UserCode, string Name, string Email, UserRole Role,
    DateTimeOffset? ReceivedAt, DateTimeOffset? ReadAt);
public sealed record InboxNotificationResponseModel(Guid NotificationId, string Title, string Content, NotificationType NotificationType,
    string? ActionUrl, string? RelatedEntityType, Guid? RelatedEntityId, DateTimeOffset PublishedAt,
    DateTimeOffset? ExpiresAt, DateTimeOffset ReceivedAt, DateTimeOffset? ReadAt);
public sealed record NotificationPublishedResponseModel(NotificationResponseModel Notification, int RecipientCount);
public sealed record NotificationReadResponseModel(int UpdatedCount);
public sealed record NotificationUnreadResponseModel(int UnreadCount);
