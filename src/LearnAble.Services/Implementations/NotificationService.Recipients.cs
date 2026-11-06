using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class NotificationService
{
    public Task<PagedResult<NotificationRecipientDto>> GetCandidatesAsync(Guid actorId, NotificationQuery query, CancellationToken ct) => Run(async () =>
    {
        Page(query);
        var actor = await Actor(actorId, ct, editor: true);
        var result = await _repository.GetCandidatesAsync(actor, query.Search, query.Role?.ToPersistence(), query.Page, query.PageSize, ct);
        return Paged(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });

    public Task<PagedResult<NotificationRecipientDto>> PreviewRecipientsAsync(Guid actorId, Guid id, NotificationQuery query, CancellationToken ct) => Run(async () =>
    {
        Page(query);
        var actor = await Actor(actorId, ct, editor: true);
        var entity = Found(await _repository.GetManagedAsync(actor, id, ct));
        Draft(entity);
        var result = await _repository.PreviewRecipientsAsync(actor, Selection(Audience(entity)), query.Search, query.Role?.ToPersistence(), query.Page, query.PageSize, ct);
        return Paged(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });

    public Task<PagedResult<NotificationRecipientDto>> GetRecipientsAsync(Guid actorId, Guid id, NotificationQuery query, CancellationToken ct) => Run(async () =>
    {
        Page(query);
        var actor = await Actor(actorId, ct, manager: true);
        var entity = Found(await _repository.GetManagedAsync(actor, id, ct));
        Require(entity.Status != LearnAble.BE.Repositories.Enums.NotificationStatus.Draft, NotificationError.Conflict, "NOT_PUBLISHED", "Use recipient preview for a Draft notification.");
        var result = await _repository.GetRecipientsAsync(actor, id, query.Search, query.Role?.ToPersistence(), query.Page, query.PageSize, ct);
        return Paged(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });
}
