using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public class CreateQuestionRequestModel
{
    public Guid ExamTypeId { get; set; }
    public Guid TopicId { get; set; }
    public string? ReferenceAnswer { get; set; }
    public string? GradingCriteria { get; set; }
    public int? MaxWords { get; set; }
    public string Content { get; set; } = string.Empty;
    public QuestionType QuestionType { get; set; } = QuestionType.Single;
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;
    public string? AudioHintText { get; set; }
    public decimal DefaultScore { get; set; } = 1.00m;
    public QuestionSourceType SourceType { get; set; } = QuestionSourceType.Manual;
}
