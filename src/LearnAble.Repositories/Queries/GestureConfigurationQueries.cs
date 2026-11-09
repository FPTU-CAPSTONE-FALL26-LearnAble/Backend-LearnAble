namespace LearnAble.BE.Repositories.Queries;

public sealed record GestureEditState(int OpenScheduleCount, int ActiveAttemptCount);
public sealed record GestureVersionRow(Guid SettingId, long Version, bool IsEnabled, Guid? UpdatedBy, DateTimeOffset UpdatedAt, int BindingCount);
