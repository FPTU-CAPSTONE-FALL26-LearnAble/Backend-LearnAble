namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateSemesterRequestModel
{
    public string SemesterName { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}
