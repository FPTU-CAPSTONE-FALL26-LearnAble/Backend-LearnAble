using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;
public class ExamQuestion
{
    public Guid ExamQuestionId { get; set; } = Guid.NewGuid();
    public Guid ExamPaperId { get; set; }
    public Guid QuestionId { get; set; }
    public int DisplayOrder { get; set; }
    public decimal MaxScore { get; set; }
    public string QuestionSnapshot { get; set; } = "{}";
    public ExamPaper ExamPaper { get; set; } = null!;
    public Question Question { get; set; } = null!;
}
