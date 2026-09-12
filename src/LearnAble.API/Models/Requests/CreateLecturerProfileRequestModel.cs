namespace LearnAble.BE.API.Models.RequestModel;

public class CreateLecturerProfileRequestModel
{
    public Guid UserId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? AcademicRank { get; set; }
    public string? OfficeRoom { get; set; }
    public DateOnly? HireDate { get; set; }
    public string? Bio { get; set; }
}
