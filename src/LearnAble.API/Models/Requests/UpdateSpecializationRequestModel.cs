namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateSpecializationRequestModel
{
    public string SpecializationName { get; set; } = string.Empty;
    public string? Description { get; set; }
}
