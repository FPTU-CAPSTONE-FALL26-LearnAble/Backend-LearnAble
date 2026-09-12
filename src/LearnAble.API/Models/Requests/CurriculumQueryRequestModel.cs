using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class CurriculumQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? MajorId { get; set; }
    public CurriculumStatus? Status { get; set; }
    public short? IntakeYear { get; set; }
    /// <summary>Available values : curriculumCode, curriculumName, intakeYear, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "CurriculumCode";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
