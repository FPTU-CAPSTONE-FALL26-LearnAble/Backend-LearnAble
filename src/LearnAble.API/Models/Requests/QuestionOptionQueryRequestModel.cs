namespace LearnAble.BE.API.Models.RequestModel;

public class QuestionOptionQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? QuestionId { get; set; }
    public bool? IsCorrect { get; set; }
    /// <summary>Available values : displayOrder, content, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "DisplayOrder";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
