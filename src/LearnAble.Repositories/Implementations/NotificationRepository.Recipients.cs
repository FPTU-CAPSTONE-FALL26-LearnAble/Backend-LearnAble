using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class NotificationRepository
{
    private IQueryable<AppUser> Directory(AppUser actor)
    {
        if (actor.UserId != _scope.UserId || actor.Status != UserStatus.Active ||
            (actor.Role == UserRole.Admin) != _scope.IsSystemAdministrator ||
            actor.Role is not (UserRole.Admin or UserRole.Staff) ||
            (actor.Role == UserRole.Staff && actor.UniversityId != _scope.UniversityId))
        {
            throw new UniversityAccessException("Recipient directory is outside this account's scope.");
        }
        // Explicitly scoped notification directory; this does not alter Users API permissions.
        var query = Context.AppUsers.IgnoreQueryFilters().AsNoTracking().Where(user => user.Status == UserStatus.Active);
        return actor.Role == UserRole.Admin ? query : query.Where(user => user.UniversityId == actor.UniversityId && user.Role != UserRole.Admin);
    }

    private IQueryable<AppUser> Audience(AppUser actor, NotificationAudienceQuery audience)
    {
        var query = Directory(actor);
        return audience.Type switch
        {
            "Users" => query.Where(user => audience.UserIds.Contains(user.UserId)),
            "Roles" => query.Where(user => audience.Roles.Contains(user.Role)),
            "University" => query,
            "System" when actor.Role == UserRole.Admin => query,
            _ => query.Where(_ => false)
        };
    }

    private static async Task<Page<NotificationRecipientRow>> CandidatePage(IQueryable<AppUser> query, int page, int size, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var rows = await query.OrderBy(user => user.UserCode).ThenBy(user => user.UserId).Skip((page - 1) * size).Take(size)
            .Select(user => new NotificationRecipientRow(user.UserId, user.UserCode, user.FullName, user.Email, user.Role, null, null)).ToListAsync(ct);
        return new(rows, count);
    }

    public Task<Page<NotificationRecipientRow>> GetCandidatesAsync(AppUser actor, string? search, UserRole? role, int page, int size, CancellationToken ct)
    {
        var query = Filter(Directory(actor), search, role);
        return CandidatePage(query, page, size, ct);
    }

    private static IQueryable<AppUser> Filter(IQueryable<AppUser> query, string? search, UserRole? role)
    {

        if (role.HasValue)
        {
            query = query.Where(user => user.Role == role);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(user => user.UserCode.ToUpper().Contains(term) || user.FullName.ToUpper().Contains(term) || user.Email.ToUpper().Contains(term));
        }
        return query;
    }

    public Task<Page<NotificationRecipientRow>> PreviewRecipientsAsync(AppUser actor, NotificationAudienceQuery audience, string? search, UserRole? role, int page, int size, CancellationToken ct)
    {
        return CandidatePage(Filter(Audience(actor, audience), search, role), page, size, ct);
    }

    public Task<List<Guid>> ResolveRecipientsAsync(AppUser actor, NotificationAudienceQuery audience, CancellationToken ct)
    {
        return Audience(actor, audience).OrderBy(user => user.UserId).Select(user => user.UserId).ToListAsync(ct);
    }

    public async Task<Page<NotificationRecipientRow>> GetRecipientsAsync(AppUser actor, Guid id, string? search, UserRole? role, int page, int size, CancellationToken ct)
    {
        var parent = await GetManagedAsync(actor, id, ct);
        if (parent is null)
        {
            throw new UniversityAccessException("Notification is outside the management scope.");
        }
        var eligibleUsers = Filter(Context.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(user => parent.UniversityId == null || user.UniversityId == parent.UniversityId), search, role);
        var matchingIds = eligibleUsers.Select(user => user.UserId);
        var query = Context.UserNotifications.AsNoTracking().Where(receipt => receipt.NotificationId == id && matchingIds.Contains(receipt.UserId));
        var count = await query.CountAsync(ct);
        var receipts = await query.OrderBy(receipt => receipt.UserId).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var ids = receipts.Select(receipt => receipt.UserId).ToArray();
        // Only the actual delivery page is looked up, including inactive historical recipients.
        var users = await Context.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(user => ids.Contains(user.UserId) && (parent.UniversityId == null || user.UniversityId == parent.UniversityId))
            .ToDictionaryAsync(user => user.UserId, ct);
        return new(receipts.Where(receipt => users.ContainsKey(receipt.UserId)).Select(receipt =>
        {
            var user = users[receipt.UserId];
            return new NotificationRecipientRow(user.UserId, user.UserCode, user.FullName, user.Email, user.Role, receipt.ReceivedAt, receipt.ReadAt);
        }).ToList(), count);
    }
}
