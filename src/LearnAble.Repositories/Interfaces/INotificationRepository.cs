using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface INotificationRepository
{
    Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct);
    Task LockForWriteAsync(CancellationToken ct);
    Task<IRepositoryTransaction?> BeginWriteAsync(CancellationToken ct);
    Task<Page<Notification>> GetManagedAsync(AppUser actor, NotificationFilter filter, CancellationToken ct);
    Task<Notification?> GetManagedAsync(AppUser actor, Guid id, CancellationToken ct);
    Task<Page<NotificationRecipientRow>> GetCandidatesAsync(AppUser actor, string? search, UserRole? role, int page, int size, CancellationToken ct);
    Task<Page<NotificationRecipientRow>> PreviewRecipientsAsync(AppUser actor, NotificationAudienceQuery audience, string? search, UserRole? role, int page, int size, CancellationToken ct);
    Task<List<Guid>> ResolveRecipientsAsync(AppUser actor, NotificationAudienceQuery audience, CancellationToken ct);
    Task<Page<NotificationRecipientRow>> GetRecipientsAsync(AppUser actor, Guid id, string? search, UserRole? role, int page, int size, CancellationToken ct);
    Task<Page<UserNotification>> GetInboxAsync(Guid userId, DateTimeOffset now, bool unreadOnly, int page, int size, CancellationToken ct);
    Task<UserNotification?> GetInboxAsync(Guid userId, Guid id, DateTimeOffset now, CancellationToken ct);
    Task<int> GetUnreadCountAsync(Guid userId, DateTimeOffset now, CancellationToken ct);
    Task<int> MarkReadAsync(Guid userId, Guid? id, DateTimeOffset now, CancellationToken ct);
    Task<Notification?> GetByDeduplicationKeyAsync(string key, CancellationToken ct);
    void Add(Notification notification);
    void AddRecipients(IEnumerable<UserNotification> receipts);
    void Remove(Notification notification);
    Task SaveAsync(CancellationToken ct);
}
