namespace LearnAble.BE.API.Models.RequestModel;

public class DepartmentQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public bool? IsActive { get; set; }
    public Guid? UniversityId { get; set; }
    /// <summary>Available values : departmentCode, departmentName, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "DepartmentCode";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
