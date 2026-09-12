namespace LearnAble.BE.API.Models.RequestModel;

public class CreateDepartmentRequestModel
{
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
}
