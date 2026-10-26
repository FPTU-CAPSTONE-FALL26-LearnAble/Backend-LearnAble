namespace LearnAble.BE.API.Models.ResponseModel;
public class QuestionResponseModel
{
    public Guid ExamTypeId { get; set; }
    public string? ExamTypeCode { get; set; }
    public string? ExamTypeName { get; set; }
    public Guid QuestionId { get; set; }
    public Guid TopicId { get; set; }
    public Guid CreatedBy { get; set; }
    public string CreatorRole { get; set; } = string.Empty;
    public string? ReferenceAnswer { get; set; }
    public string? GradingCriteria { get; set; }
    public int? MaxWords { get; set; }
    public string Content { get; set; } = string.Empty;
    public string QuestionType { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public string? AudioHintText { get; set; }
    public decimal DefaultScore { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<QuestionOptionResponseModel> Options { get; set; } = new();
}
