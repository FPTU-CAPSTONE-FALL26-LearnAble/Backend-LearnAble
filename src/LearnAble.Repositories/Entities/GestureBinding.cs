namespace LearnAble.BE.Repositories.Entities;

public sealed class GestureBinding
{
    public Guid BindingId { get; set; } = Guid.NewGuid();
    public Guid SettingId { get; set; }
    public string GestureCode { get; set; } = "";
    public string ActionCode { get; set; } = "";
    public bool IsEnabled { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public GestureSetting Setting { get; set; } = null!;
}
