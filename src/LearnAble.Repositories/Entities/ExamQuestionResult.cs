using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public class ExamQuestionResult
{
    public Guid AttemptId { get; set; }
    public Guid ExamQuestionId { get; set; }
    public decimal? Score { get; set; }
    public decimal MaxScore { get; set; }
    public ExamGradingMethod GradingMethod { get; set; }
    public long SourceAnswerRevision { get; set; }
    public string SourceSnapshotDigest { get; set; } = "";
    public DateTimeOffset? GradedAt { get; set; }
    public Guid? GradedBy { get; set; }
    public string? Feedback { get; set; }
    public ExamResult Result { get; set; } = null!;
    public AttemptQuestionSnapshot Question { get; set; } = null!;
}
