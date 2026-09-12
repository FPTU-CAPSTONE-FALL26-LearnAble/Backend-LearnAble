namespace LearnAble.BE.API.Models.RequestModel;

public class QuestionOptionQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? QuestionId { get; set; }
    public bool? IsCorrect { get; set; }
    public string SortBy { get; set; } = "DisplayOrder"; // eg: "content" or "-displayOrder"
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
