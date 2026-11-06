namespace LearnAble.BE.Repositories.Entities;

public sealed class UserNotification
{
    public Guid NotificationId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Notification Notification { get; set; } = null!;
}
