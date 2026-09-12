namespace LearnAble.BE.API.Models.ResponseModel;

public class SpecializationResponseModel
{
    public Guid SpecializationId { get; set; }
    public Guid MajorId { get; set; }
    public string SpecializationCode { get; set; } = string.Empty;
    public string SpecializationName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
