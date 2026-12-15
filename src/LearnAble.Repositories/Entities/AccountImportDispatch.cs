namespace LearnAble.BE.Repositories.Entities;

public sealed class AccountImportDispatch
{
    public Guid MessageId { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public DateTimeOffset AvailableAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int Attempts { get; set; }
    public bool DeadLetter { get; set; }
}
