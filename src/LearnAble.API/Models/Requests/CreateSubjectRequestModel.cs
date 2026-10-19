namespace LearnAble.BE.API.Models.RequestModel;

public class CreateSubjectRequestModel
{
    public Guid UniversityId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectNameEn { get; set; } = string.Empty;
    public string? SubjectNameVi { get; set; }
    public string? Description { get; set; }
}
