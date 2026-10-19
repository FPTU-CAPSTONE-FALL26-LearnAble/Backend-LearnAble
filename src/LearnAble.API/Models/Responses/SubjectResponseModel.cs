namespace LearnAble.BE.API.Models.ResponseModel;

public class SubjectResponseModel
{
    public Guid SubjectId { get; set; }
    public Guid UniversityId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectNameEn { get; set; } = string.Empty;
    public string? SubjectNameVi { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
