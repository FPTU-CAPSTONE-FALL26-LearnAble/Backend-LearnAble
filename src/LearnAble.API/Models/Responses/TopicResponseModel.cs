namespace LearnAble.BE.API.Models.ResponseModel;

public class TopicResponseModel
{
    public Guid TopicId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid? SyllabusId { get; set; }
    public string? TopicCode { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public short DisplayOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
