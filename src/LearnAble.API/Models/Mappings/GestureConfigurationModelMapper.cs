using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class GestureConfigurationModelMapper
{
    public static GestureConfigurationRequest ToServiceDto(this GestureConfigurationRequestModel model) => new(
        model.IsEnabled!.Value, model.PreferredHand, model.ConfidenceThreshold!.Value, model.HoldDurationMs!.Value,
        model.CooldownMs!.Value, model.RequireRelease!.Value,
        model.Bindings!.Select(binding => new GestureBindingRequest(binding.GestureCode, binding.ActionCode, binding.IsEnabled!.Value)).ToList());

    public static GestureConfigurationResponseModel ToResponseModel(this GestureConfigurationDto dto) => new(
        dto.SettingId, dto.Version, dto.IsEnabled, dto.PreferredHand, dto.ConfidenceThreshold, dto.HoldDurationMs,
        dto.CooldownMs, dto.RequireRelease, dto.UpdatedAt,
        dto.Bindings.Select(binding => new GestureBindingResponseModel(binding.BindingId, binding.GestureCode, binding.ActionCode, binding.IsEnabled)).ToList());

    public static GestureCatalogResponseModel ToResponseModel(this GestureCatalogDto dto) => new(
        dto.Gestures.Select(item => new GestureCodeResponseModel(item.Code, item.Name, item.Description)).ToList(),
        dto.Actions.Select(item => new GestureCodeResponseModel(item.Code, item.Name, item.Description)).ToList());

    public static GestureEditStatusResponseModel ToResponseModel(this GestureEditStatusDto dto) => new(
        dto.CanEdit, dto.OpenScheduleCount, dto.ActiveAttemptCount, dto.BlockingReasons);

    public static GestureVersionResponseModel ToResponseModel(this GestureVersionDto dto) => new(
        dto.SettingId, dto.Version, dto.IsEnabled, dto.UpdatedBy, dto.UpdatedAt, dto.BindingCount);
}
