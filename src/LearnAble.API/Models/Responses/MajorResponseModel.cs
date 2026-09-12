namespace LearnAble.BE.API.Models.ResponseModel;

public class MajorResponseModel
{
    public Guid MajorId { get; set; }
    public Guid DepartmentId { get; set; }
    public string MajorCode { get; set; } = string.Empty;
    public string MajorName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
