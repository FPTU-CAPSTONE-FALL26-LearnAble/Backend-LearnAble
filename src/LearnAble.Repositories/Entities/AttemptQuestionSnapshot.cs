using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class AttemptQuestionSnapshot
{
    public Guid AttemptId { get; set; }
    public Guid ExamQuestionId { get; set; }
    public int Position { get; set; }
    public QuestionType QuestionType { get; set; }
    public string ContentSnapshot { get; set; } = "{}";
    public string OptionOrder { get; set; } = "[]";
    public decimal MaxScore { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;
    public ExamQuestion ExamQuestion { get; set; } = null!;
}
