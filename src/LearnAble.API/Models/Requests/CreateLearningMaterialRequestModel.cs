namespace LearnAble.BE.API.Models.RequestModel;

public class CreateLearningMaterialRequestModel
{
    public Guid TopicId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public IFormFile File { get; set; } = null!;
}
