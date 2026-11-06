using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public class ExamResult
{
    public Guid AttemptId { get; set; }
    public decimal AutoScore { get; set; }
    public decimal? ManualScore { get; set; }
    public decimal? TotalScore { get; set; }
    public decimal MaxScore { get; set; }
    public ExamGradingStatus GradingStatus { get; set; }
    public ExamScoringPolicy ScoringPolicy { get; set; }
    public string EngineVersion { get; set; } = "";
    public string SourceAnswerDigest { get; set; } = "";
    public DateTimeOffset GradedAt { get; set; }
    public Guid GradedBy { get; set; }
    public DateTimeOffset? MarkingCompletedAt { get; set; }
    public Guid? MarkingCompletedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public string? ReviewNote { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public ExamAttempt Attempt { get; set; } = null!;
    public ICollection<ExamQuestionResult> Questions { get; set; } = new List<ExamQuestionResult>();
}
