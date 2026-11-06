using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    private readonly IUniversityContext _scope;

    public NotificationRepository(LearnAbleDbContext context, IUniversityContext scope) : base(context)
    {
        _scope = scope;
    }

    public Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct)
    {
        // Narrow identity lookup is required for Admin's own account, which is not
        // exposed by the account-management AppUser filter. Caller comes from JWT.
        return Context.AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId && user.UserId == _scope.UserId, ct);
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(CancellationToken ct)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(ct);
        try
        {
            await LockForWriteAsync(ct);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task LockForWriteAsync(CancellationToken ct)
    {
        if (!Context.Database.IsRelational()) return Task.CompletedTask;
        if (Context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Notification locking requires the caller's transaction.");
        return Context.Database.ExecuteSqlRawAsync("LOCK TABLE notification IN SHARE ROW EXCLUSIVE MODE", ct);
    }

    private IQueryable<Notification> Managed(AppUser actor)
    {
        var query = Context.Notifications.AsQueryable();
        return actor.Role switch
        {
            UserRole.Admin => query.Where(notification => notification.UniversityId == null),
            UserRole.Staff => query.Where(notification => notification.UniversityId == actor.UniversityId && notification.NotificationType != NotificationType.ExamSchedulePublished),
            UserRole.Examiner => query.Where(notification => notification.UniversityId == actor.UniversityId && notification.NotificationType == NotificationType.ExamSchedulePublished),
            _ => query.Where(_ => false)
        };
    }

    public async Task<Page<Notification>> GetManagedAsync(AppUser actor, NotificationFilter filter, CancellationToken ct)
    {
        var query = Managed(actor).AsNoTracking();
        if (filter.Status.HasValue)
        {
            query = query.Where(notification => notification.Status == filter.Status);
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToUpperInvariant();
            query = query.Where(notification => notification.Title.ToUpper().Contains(search));
        }
        return new(await query.OrderByDescending(notification => notification.CreatedAt).ThenBy(notification => notification.NotificationId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct), await query.CountAsync(ct));
    }

    public Task<Notification?> GetManagedAsync(AppUser actor, Guid id, CancellationToken ct)
    {
        return Managed(actor).SingleOrDefaultAsync(notification => notification.NotificationId == id, ct);
    }

    public Task<Notification?> GetByDeduplicationKeyAsync(string key, CancellationToken ct)
    {
        return Context.Notifications.SingleOrDefaultAsync(notification => notification.DeduplicationKey == key, ct);
    }

    public void Add(Notification notification) => Context.Notifications.Add(notification);
    public void AddRecipients(IEnumerable<UserNotification> receipts) => Context.UserNotifications.AddRange(receipts);
    public void Remove(Notification notification) => Context.Notifications.Remove(notification);
    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);
}
