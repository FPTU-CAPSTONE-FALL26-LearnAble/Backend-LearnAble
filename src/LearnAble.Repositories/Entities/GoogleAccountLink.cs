namespace LearnAble.BE.Repositories.Entities;

public sealed class GoogleAccountLink
{
    public Guid UserId { get; set; }
    public string Subject { get; set; } = string.Empty;
}
