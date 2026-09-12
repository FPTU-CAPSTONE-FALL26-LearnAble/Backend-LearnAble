namespace LearnAble.BE.API.Models.ResponseModel;

public class QuestionOptionResponseModel
{
    public Guid OptionId { get; set; }
    public Guid QuestionId { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public short DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
