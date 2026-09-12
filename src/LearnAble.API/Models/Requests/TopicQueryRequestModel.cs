namespace LearnAble.BE.API.Models.RequestModel;

public class TopicQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? SyllabusId { get; set; }
    public bool? IsActive { get; set; }
    /// <summary>Available values : displayOrder, topicName, topicCode, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "DisplayOrder";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
