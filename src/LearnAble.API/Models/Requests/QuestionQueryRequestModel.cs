using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public class QuestionQueryRequestModel
{
    public QuestionPurpose? Purpose { get; set; }
    public Guid? ExamTypeId { get; set; }
    public string? SearchTerm { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? CreatedBy { get; set; }
    public QuestionType? QuestionType { get; set; }
    public QuestionDifficulty? Difficulty { get; set; }
    public QuestionStatus? Status { get; set; }
    /// <summary>Available values : createdAt, content, difficulty, defaultScore. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "-CreatedAt";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
