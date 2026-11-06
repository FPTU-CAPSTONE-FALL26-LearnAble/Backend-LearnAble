using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class NotificationService
{
    public Task<PagedResult<InboxNotificationDto>> GetInboxAsync(Guid actorId, NotificationQuery query, CancellationToken ct) => Run(async () =>
    {
        Page(query);
        await Actor(actorId, ct);
        var result = await _repository.GetInboxAsync(actorId, Now(), query.UnreadOnly, query.Page, query.PageSize, ct);
        return Paged(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });

    public Task<InboxNotificationDto> GetInboxAsync(Guid actorId, Guid id, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, ct);
        var receipt = await _repository.GetInboxAsync(actorId, id, Now(), ct);
        Require(receipt is not null, NotificationError.NotFound, "NOTIFICATION_NOT_FOUND", "Notification not found in your inbox.");
        return Map(receipt!);
    });

    public Task<int> UnreadCountAsync(Guid actorId, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, ct);
        return await _repository.GetUnreadCountAsync(actorId, Now(), ct);
    });

    public Task<int> ReadAsync(Guid actorId, Guid? id, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, ct);
        var now = Now();
        if (id.HasValue)
        {
            Require(await _repository.GetInboxAsync(actorId, id.Value, now, ct) is not null,
                NotificationError.NotFound, "NOTIFICATION_NOT_FOUND", "Notification not found in your inbox.");
        }
        return await _repository.MarkReadAsync(actorId, id, now, ct);
    });
}
