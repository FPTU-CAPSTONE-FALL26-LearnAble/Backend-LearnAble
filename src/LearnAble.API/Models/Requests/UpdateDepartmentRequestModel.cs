namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateDepartmentRequestModel
{
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
}
