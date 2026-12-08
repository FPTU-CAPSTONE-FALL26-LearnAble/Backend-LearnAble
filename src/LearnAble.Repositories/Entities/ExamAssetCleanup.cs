namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamAssetCleanup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Bucket { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
    public int Attempts { get; set; }
}
