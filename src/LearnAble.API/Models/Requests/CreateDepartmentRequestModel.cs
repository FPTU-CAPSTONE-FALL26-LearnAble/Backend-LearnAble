namespace LearnAble.BE.API.Models.RequestModel;

public class CreateDepartmentRequestModel
{
    public Guid UniversityId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
}
