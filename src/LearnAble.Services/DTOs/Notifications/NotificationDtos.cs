using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;

public sealed record NotificationAudienceDto(NotificationAudienceType Type, List<Guid>? UserIds = null, List<UserRole>? Roles = null);
public sealed record NotificationWriteRequest(string Title, string Content, NotificationType NotificationType,
    string? ActionUrl, DateTimeOffset? ExpiresAt, NotificationAudienceDto Audience);
public sealed record NotificationQuery(int Page = 1, int PageSize = 20, string? Search = null, NotificationStatus? Status = null, bool UnreadOnly = false, UserRole? Role = null);
public sealed record NotificationDto(Guid NotificationId, Guid? UniversityId, Guid? CreatedBy, string Title, string Content,
    NotificationType NotificationType, string? ActionUrl, string? RelatedEntityType, Guid? RelatedEntityId,
    NotificationAudienceDto Audience, NotificationStatus Status, DateTimeOffset? PublishedAt, DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid Revision);
public sealed record NotificationRecipientDto(Guid UserId, string UserCode, string Name, string Email, UserRole Role,
    DateTimeOffset? ReceivedAt, DateTimeOffset? ReadAt);
public sealed record InboxNotificationDto(Guid NotificationId, string Title, string Content, NotificationType NotificationType,
    string? ActionUrl, string? RelatedEntityType, Guid? RelatedEntityId, DateTimeOffset PublishedAt,
    DateTimeOffset? ExpiresAt, DateTimeOffset ReceivedAt, DateTimeOffset? ReadAt);
public sealed record NotificationPublishedDto(NotificationDto Notification, int RecipientCount);
public sealed record NotificationReadDto(int UpdatedCount);
public sealed record NotificationUnreadDto(int UnreadCount);
