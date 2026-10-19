namespace LearnAble.BE.API.Models.ResponseModel;

public class DepartmentResponseModel
{
    public Guid DepartmentId { get; set; }
    public Guid UniversityId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
