namespace LearnAble.BE.API.Models.RequestModel;

public class CreateSyllabusRequestModel
{
    public Guid SubjectId { get; set; }
    public string SyllabusCode { get; set; } = string.Empty;
    public string SyllabusName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
}
