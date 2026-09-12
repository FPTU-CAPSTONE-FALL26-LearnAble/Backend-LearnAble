namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateUserRequestModel
{
    public string FullName { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Phone { get; set; }
}
