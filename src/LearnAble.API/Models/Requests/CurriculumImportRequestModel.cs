namespace LearnAble.BE.API.Models.RequestModel;

public sealed class CurriculumImportRequestModel
{
    public IFormFile File { get; set; } = null!;
}
