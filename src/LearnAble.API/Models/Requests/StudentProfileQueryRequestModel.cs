using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class StudentProfileQueryRequestModel
{
    public Guid? UserId { get; set; }
    public Guid? MajorId { get; set; }
    public Guid? SpecializationId { get; set; }
    public Guid? CurriculumId { get; set; }
    public EnrollmentStatus? EnrollmentStatus { get; set; }
    public short? IntakeYear { get; set; }
    /// <summary>Available values : createdAt, intakeYear, currentSemester. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "CreatedAt";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
