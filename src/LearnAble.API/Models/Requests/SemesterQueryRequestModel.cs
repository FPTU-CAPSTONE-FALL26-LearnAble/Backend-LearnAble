using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class SemesterQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public SemesterStatus? Status { get; set; }
    public string? AcademicYear { get; set; }
    public Guid? UniversityId { get; set; }
    /// <summary>Available values : startDate, semesterCode, semesterName, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "StartDate";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
