namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateTopicRequestModel
{
    public string TopicName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public short DisplayOrder { get; set; } = 1;
}
