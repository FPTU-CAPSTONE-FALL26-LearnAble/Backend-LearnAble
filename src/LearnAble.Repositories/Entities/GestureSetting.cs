namespace LearnAble.BE.Repositories.Entities;

public sealed class GestureSetting
{
    public Guid SettingId { get; set; } = Guid.NewGuid();
    public long Version { get; set; }
    public bool IsEnabled { get; set; }
    public string PreferredHand { get; set; } = "Either";
    public decimal ConfidenceThreshold { get; set; } = 0.85m;
    public int HoldDurationMs { get; set; } = 500;
    public int CooldownMs { get; set; } = 1000;
    public bool RequireRelease { get; set; } = true;
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ICollection<GestureBinding> Bindings { get; set; } = new List<GestureBinding>();
}
