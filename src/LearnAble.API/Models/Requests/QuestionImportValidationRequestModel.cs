namespace LearnAble.BE.API.Models.RequestModel;

public class QuestionImportValidationRequestModel
{
    public Guid? ExamPaperId { get; set; }
    public IFormFile File { get; set; } = null!;
}
