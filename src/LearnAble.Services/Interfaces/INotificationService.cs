using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface INotificationService
{
    Task<NotificationDto> CreateAsync(Guid actorId, NotificationWriteRequest request, CancellationToken ct);
    Task<PagedResult<NotificationDto>> GetManagedAsync(Guid actorId, NotificationQuery query, CancellationToken ct);
    Task<NotificationDto> GetManagedAsync(Guid actorId, Guid id, CancellationToken ct);
    Task<NotificationDto> UpdateAsync(Guid actorId, Guid id, Guid revision, NotificationWriteRequest request, CancellationToken ct);
    Task DeleteAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<NotificationPublishedDto> PublishAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<NotificationDto> ArchiveAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<PagedResult<NotificationRecipientDto>> GetCandidatesAsync(Guid actorId, NotificationQuery query, CancellationToken ct);
    Task<PagedResult<NotificationRecipientDto>> PreviewRecipientsAsync(Guid actorId, Guid id, NotificationQuery query, CancellationToken ct);
    Task<PagedResult<NotificationRecipientDto>> GetRecipientsAsync(Guid actorId, Guid id, NotificationQuery query, CancellationToken ct);
    Task<PagedResult<InboxNotificationDto>> GetInboxAsync(Guid actorId, NotificationQuery query, CancellationToken ct);
    Task<InboxNotificationDto> GetInboxAsync(Guid actorId, Guid id, CancellationToken ct);
    Task<int> UnreadCountAsync(Guid actorId, CancellationToken ct);
    Task<int> ReadAsync(Guid actorId, Guid? id, CancellationToken ct);
}
