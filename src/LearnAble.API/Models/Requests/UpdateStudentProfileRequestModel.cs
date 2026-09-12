namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateStudentProfileRequestModel
{
    public Guid? SpecializationId { get; set; }
    public short CurrentSemester { get; set; } = 1;
}
