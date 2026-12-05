using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public class CreateQuestionRequestModel
{
    public QuestionPurpose Purpose { get; set; } = QuestionPurpose.Official;
    public Guid ExamTypeId { get; set; }
    public Guid TopicId { get; set; }
    public string? ReferenceAnswer { get; set; }
    public string? GradingCriteria { get; set; }
    /// <summary>Essay format: Text (default) or PlantUml.</summary>
    public string? AnswerFormat { get; set; }
    public int? MaxWords { get; set; }
    public string Content { get; set; } = string.Empty;
    public QuestionType QuestionType { get; set; } = QuestionType.Single;
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;
    public decimal DefaultScore { get; set; } = 1.00m;
}
