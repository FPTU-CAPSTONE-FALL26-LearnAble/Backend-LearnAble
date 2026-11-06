using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class NotificationService : INotificationService
{
    private readonly INotificationRepository _repository;
    private readonly IUniversityAccessContext _scope;
    private readonly TimeProvider _time;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public NotificationService(INotificationRepository repository, IUniversityAccessContext scope, TimeProvider time)
    {
        _repository = repository;
        _scope = scope;
        _time = time;
    }

    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }
    private async Task<AppUser> Actor(Guid id, CancellationToken ct, bool manager = false, bool editor = false)
    {
        var actor = await _repository.GetActorAsync(id, ct);
        Require(actor is not null && actor.Status == LearnAble.BE.Repositories.Enums.UserStatus.Active &&
            (actor.Role == LearnAble.BE.Repositories.Enums.UserRole.Admin) == _scope.IsSystemAdministrator &&
            (_scope.IsSystemAdministrator || actor.UniversityId == _scope.UniversityId), NotificationError.Forbidden, "FORBIDDEN", "An active account in this scope is required.");
        var role = actor!.Role.ToContract();
        Require(!manager || role is UserRole.Admin or UserRole.Staff or UserRole.Examiner, NotificationError.Forbidden, "FORBIDDEN", "Notification management is not allowed.");
        Require(!editor || role is UserRole.Admin or UserRole.Staff, NotificationError.Forbidden, "FORBIDDEN", "Only Admin or Staff can manage manual announcements.");
        return actor;
    }
    private static void Require(bool condition, NotificationError error, string code, string message)
    {
        if (!condition) throw new NotificationException(error, code, message);
    }
    private static Notification Found(Notification? value) => value ?? throw new NotificationException(NotificationError.NotFound, "NOTIFICATION_NOT_FOUND", "Notification not found.");
    private static void Revision(Guid expected, Notification entity) => Require(expected == entity.Revision, NotificationError.PreconditionFailed, "NOTIFICATION_CHANGED", "Resource changed. Reload and retry.");
    private static void Draft(Notification entity) => Require(entity.Status == LearnAble.BE.Repositories.Enums.NotificationStatus.Draft, NotificationError.Conflict, "NOT_DRAFT", "Only a Draft notification can be edited, deleted or published.");
    private static void Page(NotificationQuery query)
    {
        Require(query.Page is > 0 and <= 100000 && query.PageSize is >= 1 and <= 100 && query.Search?.Length is not > 100 &&
            (!query.Status.HasValue || Enum.IsDefined(query.Status.Value)) && (!query.Role.HasValue || Enum.IsDefined(query.Role.Value)),
            NotificationError.InvalidRequest, "INVALID_QUERY", "Invalid pagination, search or enum filter.");
    }
    private static PagedResult<T> Paged<T>(List<T> items, int total, NotificationQuery query) => new() { Items = items, TotalCount = total, PageNumber = query.Page, PageSize = query.PageSize };
    private static NotificationAudienceDto Audience(Notification notification) => JsonSerializer.Deserialize<NotificationAudienceDto>(notification.AudienceConfig, Json)!;
    private static NotificationAudienceQuery Selection(NotificationAudienceDto audience) => new(audience.Type.ToString(), audience.UserIds ?? [], audience.Roles?.Select(role => role.ToPersistence()).ToList() ?? []);
    private static NotificationDto Map(Notification entity) => new(entity.NotificationId, entity.UniversityId, entity.CreatedBy, entity.Title, entity.Content,
        entity.NotificationType.ToContract(), entity.ActionUrl, entity.RelatedEntityType, entity.RelatedEntityId, Audience(entity), entity.Status.ToContract(),
        entity.PublishedAt, entity.ExpiresAt, entity.CreatedAt, entity.UpdatedAt, entity.Revision);
    private static NotificationRecipientDto Map(NotificationRecipientRow row) => new(row.UserId, row.UserCode, row.Name, row.Email, row.Role.ToContract(), row.ReceivedAt, row.ReadAt);
    private static InboxNotificationDto Map(UserNotification receipt)
    {
        var entity = receipt.Notification;
        return new(entity.NotificationId, entity.Title, entity.Content, entity.NotificationType.ToContract(), entity.ActionUrl,
            entity.RelatedEntityType, entity.RelatedEntityId, entity.PublishedAt!.Value, entity.ExpiresAt, receipt.ReceivedAt, receipt.ReadAt);
    }
    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await action());
        return result;
    }
}
