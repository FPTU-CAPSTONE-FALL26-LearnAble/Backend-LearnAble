namespace LearnAble.BE.API.Models.RequestModel;

public class SpecializationQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public Guid? MajorId { get; set; }
    public bool? IsActive { get; set; }
    public string SortBy { get; set; } = "SpecializationCode"; // eg: "specializationName" or "-createdAt"
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
