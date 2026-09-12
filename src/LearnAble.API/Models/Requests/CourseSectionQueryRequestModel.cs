using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class CourseSectionQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? SemesterId { get; set; }
    public Guid? LecturerId { get; set; }
    public CourseSectionStatus? Status { get; set; }
    /// <summary>Available values : sectionCode, capacity, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "SectionCode";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
