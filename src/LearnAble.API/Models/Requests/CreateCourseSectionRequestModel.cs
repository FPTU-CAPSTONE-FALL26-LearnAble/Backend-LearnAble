namespace LearnAble.BE.API.Models.RequestModel;

public class CreateCourseSectionRequestModel
{
    public Guid SubjectId { get; set; }
    public Guid SemesterId { get; set; }
    public Guid? LecturerId { get; set; }
    public string SectionCode { get; set; } = string.Empty;
    public short? Capacity { get; set; }
}
