namespace LearnAble.BE.API.Models.RequestModel;

public class CreateSemesterRequestModel
{
    public Guid UniversityId { get; set; }
    public string SemesterCode { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}
