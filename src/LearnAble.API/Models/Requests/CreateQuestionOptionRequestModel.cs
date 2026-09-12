namespace LearnAble.BE.API.Models.RequestModel;

public class CreateQuestionOptionRequestModel
{
    public Guid QuestionId { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public short DisplayOrder { get; set; }
}
