namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateCourseSectionRequestModel
{
    public Guid? LecturerId { get; set; }
    public short? Capacity { get; set; }
}
