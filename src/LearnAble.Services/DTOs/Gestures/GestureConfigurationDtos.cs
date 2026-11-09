namespace LearnAble.BE.Services.DTOs;

public sealed record GestureBindingRequest(string GestureCode, string ActionCode, bool IsEnabled);
public sealed record GestureConfigurationRequest(bool IsEnabled, string PreferredHand, decimal ConfidenceThreshold,
    int HoldDurationMs, int CooldownMs, bool RequireRelease, List<GestureBindingRequest> Bindings);
public sealed record GestureRevisionDto(Guid SettingId, long Version);
public sealed record GestureBindingDto(Guid BindingId, string GestureCode, string ActionCode, bool IsEnabled);
public sealed record GestureConfigurationDto(Guid SettingId, long Version, bool IsEnabled, string PreferredHand,
    decimal ConfidenceThreshold, int HoldDurationMs, int CooldownMs, bool RequireRelease, DateTimeOffset UpdatedAt,
    List<GestureBindingDto> Bindings);
public sealed record GestureCodeDto(string Code, string Name, string? Description = null);
public sealed record GestureCatalogDto(IReadOnlyList<GestureCodeDto> Gestures, IReadOnlyList<GestureCodeDto> Actions);
public sealed record GestureEditStatusDto(bool CanEdit, int OpenScheduleCount, int ActiveAttemptCount, List<string> BlockingReasons);
public sealed record GestureVersionDto(Guid SettingId, long Version, bool IsEnabled, Guid? UpdatedBy, DateTimeOffset UpdatedAt, int BindingCount);
