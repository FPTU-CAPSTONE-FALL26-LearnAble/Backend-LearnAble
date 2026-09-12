namespace LearnAble.BE.API.Models.RequestModel;

public class DepartmentQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public bool? IsActive { get; set; }
    public string SortBy { get; set; } = "DepartmentCode"; // eg: "departmentName" or "-createdAt"
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
