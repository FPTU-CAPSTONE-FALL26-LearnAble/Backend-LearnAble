using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class NotificationRepository
{
    private IQueryable<UserNotification> Inbox(Guid userId, DateTimeOffset now)
    {
        return Context.UserNotifications.Where(receipt => receipt.UserId == userId && userId == _scope.UserId &&
            receipt.Notification.Status == NotificationStatus.Published &&
            (!receipt.Notification.ExpiresAt.HasValue || receipt.Notification.ExpiresAt > now));
    }

    public async Task<Page<UserNotification>> GetInboxAsync(Guid userId, DateTimeOffset now, bool unreadOnly, int page, int size, CancellationToken ct)
    {
        var query = Inbox(userId, now).AsNoTracking();
        if (unreadOnly)
        {
            query = query.Where(receipt => receipt.ReadAt == null);
        }
        return new(await query.Include(receipt => receipt.Notification).OrderByDescending(receipt => receipt.ReceivedAt)
            .ThenBy(receipt => receipt.NotificationId).Skip((page - 1) * size).Take(size).ToListAsync(ct), await query.CountAsync(ct));
    }

    public Task<UserNotification?> GetInboxAsync(Guid userId, Guid id, DateTimeOffset now, CancellationToken ct)
    {
        return Inbox(userId, now).AsNoTracking().Include(receipt => receipt.Notification).SingleOrDefaultAsync(receipt => receipt.NotificationId == id, ct);
    }

    public Task<int> GetUnreadCountAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        return Inbox(userId, now).CountAsync(receipt => receipt.ReadAt == null, ct);
    }

    public async Task<int> MarkReadAsync(Guid userId, Guid? id, DateTimeOffset now, CancellationToken ct)
    {
        var query = Inbox(userId, now).Where(receipt => receipt.ReadAt == null && (!id.HasValue || receipt.NotificationId == id));
        if (Context.Database.IsRelational())
        {
            // Conditional UPDATE preserves the first read time even under concurrent calls.
            return await query.ExecuteUpdateAsync(update => update.SetProperty(receipt => receipt.ReadAt, now), ct);
        }
        var receipts = await query.ToListAsync(ct);
        foreach (var receipt in receipts)
        {
            receipt.ReadAt = now;
        }
        await SaveAsync(ct);
        return receipts.Count;
    }
}
