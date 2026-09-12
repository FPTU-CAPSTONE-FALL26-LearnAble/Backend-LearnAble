namespace LearnAble.BE.Repositories.Entities;

public class QuestionOption
{
    public Guid OptionId { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool IsCorrect { get; set; } = false;
    public short DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Question Question { get; set; } = null!;
}
