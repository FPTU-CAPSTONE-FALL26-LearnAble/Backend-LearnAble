using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Mappings;
using Storage = LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class NotificationService
{
    public Task<NotificationDto> CreateAsync(Guid actorId, NotificationWriteRequest request, CancellationToken ct) => Run(async () =>
    {
        var actor = await Actor(actorId, ct, editor: true);
        var validated = Validate(actor, request);
        await ValidateSelectedUsers(actor, validated.Audience, ct);
        var now = Now();
        var entity = new Notification { UniversityId = _scope.IsSystemAdministrator ? null : actor.UniversityId,
            CreatedBy = actorId, CreatedAt = now, UpdatedAt = now };
        Apply(entity, validated);
        _repository.Add(entity);
        await _repository.SaveAsync(ct);
        return Map(entity);
    });

    public Task<PagedResult<NotificationDto>> GetManagedAsync(Guid actorId, NotificationQuery query, CancellationToken ct) => Run(async () =>
    {
        Page(query);
        var actor = await Actor(actorId, ct, manager: true);
        var result = await _repository.GetManagedAsync(actor, new NotificationFilter(query.Page, query.PageSize, query.Search, query.Status?.ToStorage()), ct);
        return Paged(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });

    public Task<NotificationDto> GetManagedAsync(Guid actorId, Guid id, CancellationToken ct) => Run(async () =>
        Map(Found(await _repository.GetManagedAsync(await Actor(actorId, ct, manager: true), id, ct))));

    public Task<NotificationDto> UpdateAsync(Guid actorId, Guid id, Guid revision, NotificationWriteRequest request, CancellationToken ct) => Run(async () =>
    {
        var actor = await Actor(actorId, ct, editor: true);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var entity = Found(await _repository.GetManagedAsync(actor, id, ct));
        Revision(revision, entity);
        Draft(entity);
        var validated = Validate(actor, request);
        await ValidateSelectedUsers(actor, validated.Audience, ct);
        Apply(entity, validated);
        entity.UpdatedAt = Now();
        entity.Revision = Guid.NewGuid();
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(entity);
    });

    public async Task DeleteAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct)
    {
        await Run(async () =>
        {
            var actor = await Actor(actorId, ct, editor: true);
            await using var transaction = await _repository.BeginWriteAsync(ct);
            var entity = Found(await _repository.GetManagedAsync(actor, id, ct));
            Revision(revision, entity);
            Draft(entity);
            _repository.Remove(entity);
            await _repository.SaveAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return true;
        });
    }

    public Task<NotificationPublishedDto> PublishAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct) => Run(async () =>
    {
        var actor = await Actor(actorId, ct, editor: true);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var entity = Found(await _repository.GetManagedAsync(actor, id, ct));
        Revision(revision, entity);
        Draft(entity);
        var now = Now();
        Require(entity.ExpiresAt is null || entity.ExpiresAt > now, NotificationError.Conflict, "NOTIFICATION_EXPIRED", "Cannot publish an expired notification.");
        var ids = await _repository.ResolveRecipientsAsync(actor, Selection(Audience(entity)), ct);
        Require(ids.Count > 0, NotificationError.Conflict, "NO_RECIPIENTS", "No active recipients match this audience.");
        entity.Status = Storage.NotificationStatus.Published;
        entity.PublishedAt = entity.UpdatedAt = now;
        entity.Revision = Guid.NewGuid();
        _repository.AddRecipients(ids.Select(userId => new UserNotification { NotificationId = entity.NotificationId,
            Notification = entity, UserId = userId, ReceivedAt = now }));
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return new NotificationPublishedDto(Map(entity), ids.Count);
    });

    public Task<NotificationDto> ArchiveAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct) => Run(async () =>
    {
        var actor = await Actor(actorId, ct, editor: true);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var entity = Found(await _repository.GetManagedAsync(actor, id, ct));
        Revision(revision, entity);
        Require(entity.Status == Storage.NotificationStatus.Published, NotificationError.Conflict, "NOT_PUBLISHED", "Only a Published notification can be archived.");
        entity.Status = Storage.NotificationStatus.Archived;
        entity.UpdatedAt = Now();
        entity.Revision = Guid.NewGuid();
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(entity);
    });

    private async Task ValidateSelectedUsers(AppUser actor, NotificationAudienceDto audience, CancellationToken ct)
    {
        if (audience.Type == Enums.NotificationAudienceType.Users)
        {
            var ids = await _repository.ResolveRecipientsAsync(actor, Selection(audience), ct);
            Require(ids.Count == audience.UserIds!.Count, NotificationError.NotFound, "RECIPIENT_NOT_FOUND", "A selected active recipient was not found in your sending scope.");
        }
    }
    private static void Apply(Notification entity, NotificationWriteRequest request)
    {
        entity.Title = request.Title;
        entity.Content = request.Content;
        entity.NotificationType = request.NotificationType.ToStorage();
        entity.ActionUrl = request.ActionUrl;
        entity.ExpiresAt = request.ExpiresAt;
        entity.AudienceConfig = JsonSerializer.Serialize(request.Audience, Json);
    }
}
