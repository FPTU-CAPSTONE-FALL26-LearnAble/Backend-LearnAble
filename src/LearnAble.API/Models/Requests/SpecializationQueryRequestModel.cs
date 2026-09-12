namespace LearnAble.BE.API.Models.RequestModel;

public class SpecializationQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? MajorId { get; set; }
    public bool? IsActive { get; set; }
    /// <summary>Available values : specializationCode, specializationName, createdAt. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "SpecializationCode";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
