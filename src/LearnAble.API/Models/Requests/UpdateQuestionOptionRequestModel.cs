namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateQuestionOptionRequestModel
{
    public string Content { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public short DisplayOrder { get; set; }
}
