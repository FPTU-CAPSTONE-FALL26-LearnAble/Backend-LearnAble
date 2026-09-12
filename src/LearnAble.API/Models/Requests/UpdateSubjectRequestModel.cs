namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateSubjectRequestModel
{
    public string SubjectNameEn { get; set; } = string.Empty;
    public string? SubjectNameVi { get; set; }
    public string? Description { get; set; }
}
