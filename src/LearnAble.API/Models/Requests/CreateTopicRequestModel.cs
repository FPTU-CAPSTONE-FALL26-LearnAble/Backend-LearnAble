namespace LearnAble.BE.API.Models.RequestModel;

public class CreateTopicRequestModel
{
    public Guid SubjectId { get; set; }
    public Guid? SyllabusId { get; set; }
    public string? TopicCode { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public short DisplayOrder { get; set; } = 1;
}
