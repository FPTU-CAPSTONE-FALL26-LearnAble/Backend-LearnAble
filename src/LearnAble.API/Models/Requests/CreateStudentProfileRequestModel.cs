namespace LearnAble.BE.API.Models.RequestModel;

public class CreateStudentProfileRequestModel
{
    public Guid UserId { get; set; }
    public Guid MajorId { get; set; }
    public Guid? SpecializationId { get; set; }
    public Guid CurriculumId { get; set; }
    public short IntakeYear { get; set; }
    public short CurrentSemester { get; set; } = 1;
}
