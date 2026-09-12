namespace LearnAble.BE.API.Models.RequestModel;

public class LecturerProfileQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? UserId { get; set; }
    public Guid? DepartmentId { get; set; }
    /// <summary>Available values : createdAt, academicRank, hireDate. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "CreatedAt";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
