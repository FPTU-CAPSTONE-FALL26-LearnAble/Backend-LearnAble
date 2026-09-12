using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateQuestionRequestModel
{
    public string Content { get; set; } = string.Empty;
    public QuestionType QuestionType { get; set; } = QuestionType.Single;
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;
    public string? AudioHintText { get; set; }
    public decimal DefaultScore { get; set; } = 1.00m;
}
