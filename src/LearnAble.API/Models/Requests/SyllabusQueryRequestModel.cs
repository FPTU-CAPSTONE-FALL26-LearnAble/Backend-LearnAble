namespace LearnAble.BE.API.Models.RequestModel;

public class SyllabusQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? CreatedBy { get; set; }
    public bool? IsActive { get; set; }
    /// <summary>Available values : syllabusCode, syllabusName, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "SyllabusCode";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
