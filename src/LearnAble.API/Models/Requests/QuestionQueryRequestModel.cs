using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class QuestionQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? CreatedBy { get; set; }
    public QuestionType? QuestionType { get; set; }
    public QuestionDifficulty? Difficulty { get; set; }
    public QuestionStatus? Status { get; set; }
    public string SortBy { get; set; } = "-CreatedAt"; // eg: "content" or "-createdAt"
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
