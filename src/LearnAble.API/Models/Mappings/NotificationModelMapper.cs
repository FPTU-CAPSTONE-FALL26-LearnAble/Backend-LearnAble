using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class NotificationModelMapper
{
    public static NotificationWriteRequest ToServiceDto(this NotificationWriteRequestModel model) => new(model.Title, model.Content,
        model.NotificationType, model.ActionUrl, model.ExpiresAt, new(model.Audience.Type!.Value, model.Audience.UserIds, model.Audience.Roles));
    public static NotificationQuery ToServiceDto(this NotificationQueryRequestModel model) => new(model.Page, model.PageSize, model.Search, model.Status, model.UnreadOnly, model.Role);
    public static NotificationResponseModel ToResponseModel(this NotificationDto dto) => new(dto.NotificationId, dto.UniversityId,
        dto.CreatedBy, dto.Title, dto.Content, dto.NotificationType, dto.ActionUrl, dto.RelatedEntityType, dto.RelatedEntityId,
        new(dto.Audience.Type, dto.Audience.UserIds ?? [], dto.Audience.Roles ?? []), dto.Status, dto.PublishedAt, dto.ExpiresAt,
        dto.CreatedAt, dto.UpdatedAt, dto.Revision);
    public static NotificationRecipientResponseModel ToResponseModel(this NotificationRecipientDto dto) =>
        new(dto.UserId, dto.UserCode, dto.Name, dto.Email, dto.Role, dto.ReceivedAt, dto.ReadAt);
    public static InboxNotificationResponseModel ToResponseModel(this InboxNotificationDto dto) => new(dto.NotificationId, dto.Title, dto.Content,
        dto.NotificationType, dto.ActionUrl, dto.RelatedEntityType, dto.RelatedEntityId, dto.PublishedAt, dto.ExpiresAt, dto.ReceivedAt, dto.ReadAt);
    public static NotificationPublishedResponseModel ToResponseModel(this NotificationPublishedDto dto) => new(dto.Notification.ToResponseModel(), dto.RecipientCount);
    public static PagedResponseModel<NotificationResponseModel> ToResponseModel(this PagedResult<NotificationDto> dto) => PagedModelMapper.Map(dto, ToResponseModel);
    public static PagedResponseModel<NotificationRecipientResponseModel> ToResponseModel(this PagedResult<NotificationRecipientDto> dto) => PagedModelMapper.Map(dto, ToResponseModel);
    public static PagedResponseModel<InboxNotificationResponseModel> ToResponseModel(this PagedResult<InboxNotificationDto> dto) => PagedModelMapper.Map(dto, ToResponseModel);
}
