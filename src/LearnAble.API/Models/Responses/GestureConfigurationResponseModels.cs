namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record GestureBindingResponseModel(Guid BindingId, string GestureCode, string ActionCode, bool IsEnabled);
public sealed record GestureConfigurationResponseModel(Guid SettingId, long Version, bool IsEnabled, string PreferredHand,
    decimal ConfidenceThreshold, int HoldDurationMs, int CooldownMs, bool RequireRelease, DateTimeOffset UpdatedAt,
    List<GestureBindingResponseModel> Bindings);
public sealed record GestureCodeResponseModel(string Code, string Name, string? Description = null);
public sealed record GestureCatalogResponseModel(List<GestureCodeResponseModel> Gestures, List<GestureCodeResponseModel> Actions);
public sealed record GestureEditStatusResponseModel(bool CanEdit, int OpenScheduleCount, int ActiveAttemptCount, List<string> BlockingReasons);
public sealed record GestureVersionResponseModel(Guid SettingId, long Version, bool IsEnabled, Guid? UpdatedBy, DateTimeOffset UpdatedAt, int BindingCount);
