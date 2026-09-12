namespace LearnAble.BE.API.Models.RequestModel;

public class CreateMajorRequestModel
{
    public Guid DepartmentId { get; set; }
    public string MajorCode { get; set; } = string.Empty;
    public string MajorName { get; set; } = string.Empty;
    public string? Description { get; set; }
}
