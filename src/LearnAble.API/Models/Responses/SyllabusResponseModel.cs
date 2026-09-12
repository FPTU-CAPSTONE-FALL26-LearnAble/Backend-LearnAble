namespace LearnAble.BE.API.Models.ResponseModel;

public class SyllabusResponseModel
{
    public Guid SyllabusId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid? CreatedBy { get; set; }
    public string AuthorRole { get; set; } = string.Empty;
    public string SyllabusCode { get; set; } = string.Empty;
    public string SyllabusName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
