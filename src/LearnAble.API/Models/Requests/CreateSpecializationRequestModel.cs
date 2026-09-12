namespace LearnAble.BE.API.Models.RequestModel;

public class CreateSpecializationRequestModel
{
    public Guid MajorId { get; set; }
    public string SpecializationCode { get; set; } = string.Empty;
    public string SpecializationName { get; set; } = string.Empty;
    public string? Description { get; set; }
}
