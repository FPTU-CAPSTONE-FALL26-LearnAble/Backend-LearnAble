namespace LearnAble.BE.API.Models.RequestModel;

public sealed class ExamStudentImportRequestModel
{
    public IFormFile File { get; set; } = null!;
}
