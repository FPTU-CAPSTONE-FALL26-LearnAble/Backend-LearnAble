namespace LearnAble.BE.API.Models.ResponseModel;

public class CourseSectionResponseModel
{
    public Guid SectionId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid SemesterId { get; set; }
    public Guid? LecturerId { get; set; }
    public string LecturerRole { get; set; } = string.Empty;
    public string SectionCode { get; set; } = string.Empty;
    public short? Capacity { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
