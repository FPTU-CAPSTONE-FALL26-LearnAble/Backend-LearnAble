namespace LearnAble.BE.API.Models.ResponseModel;

public class LecturerProfileResponseModel
{
    public Guid LecturerProfileId { get; set; }
    public Guid UserId { get; set; }
    public string UserRole { get; set; } = string.Empty;
    public Guid? DepartmentId { get; set; }
    public string? AcademicRank { get; set; }
    public string? OfficeRoom { get; set; }
    public DateOnly? HireDate { get; set; }
    public string? Bio { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
