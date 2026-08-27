namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateUserRequestModel
{
    public string FullName { get; set; } = string.Empty;
    public DateOnly Dob { get; set; }
    public string Gender { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}
