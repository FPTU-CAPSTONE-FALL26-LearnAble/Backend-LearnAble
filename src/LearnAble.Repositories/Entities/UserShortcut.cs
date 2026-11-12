namespace LearnAble.BE.Repositories.Entities;

public sealed class UserShortcut
{
    public Guid ShortcutId { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string ActionCode { get; set; } = string.Empty;
    public string KeyCombination { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
