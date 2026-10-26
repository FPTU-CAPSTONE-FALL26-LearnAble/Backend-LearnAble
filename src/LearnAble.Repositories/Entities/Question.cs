using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class Question
{
    public Guid QuestionId { get; set; } = Guid.NewGuid();
    public Guid ExamTypeId { get; set; }
    public ExamType ExamType { get; set; } = null !;
    public Guid TopicId { get; set; }
    public Guid CreatedBy { get; set; }
    public UserRole CreatorRole { get; set; } = UserRole.Lecturer;
    public string? ReferenceAnswer { get; set; }
    public string? GradingCriteria { get; set; }
    public int? MaxWords { get; set; }
    public string Content { get; set; } = string.Empty;
    public QuestionType QuestionType { get; set; }
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;
    public string? AudioHintText { get; set; }
    public decimal DefaultScore { get; set; } = 1.00m;
    public QuestionSourceType SourceType { get; set; } = QuestionSourceType.Manual;
    public QuestionStatus Status { get; set; } = QuestionStatus.Draft;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Topic Topic { get; set; } = null !;
    public AppUser CreatedByUser { get; set; } = null !;
    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}
