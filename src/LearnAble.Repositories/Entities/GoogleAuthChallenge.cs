namespace LearnAble.BE.Repositories.Entities;

public sealed class GoogleAuthChallenge
{
    public string NonceHash { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
