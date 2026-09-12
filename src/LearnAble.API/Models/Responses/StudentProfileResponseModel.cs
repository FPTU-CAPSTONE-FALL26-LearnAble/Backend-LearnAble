namespace LearnAble.BE.API.Models.ResponseModel;

public class StudentProfileResponseModel
{
    public Guid StudentProfileId { get; set; }
    public Guid UserId { get; set; }
    public string UserRole { get; set; } = string.Empty;
    public Guid MajorId { get; set; }
    public Guid? SpecializationId { get; set; }
    public Guid CurriculumId { get; set; }
    public short IntakeYear { get; set; }
    public short CurrentSemester { get; set; }
    public string EnrollmentStatus { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
