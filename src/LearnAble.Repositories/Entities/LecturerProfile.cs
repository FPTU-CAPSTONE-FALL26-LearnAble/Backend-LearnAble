using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class LecturerProfile
{
    public Guid LecturerProfileId { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public UserRole UserRole { get; set; } = UserRole.Lecturer;
    public Guid? DepartmentId { get; set; }
    public string? AcademicRank { get; set; }
    public string? OfficeRoom { get; set; }
    public DateOnly? HireDate { get; set; }
    public string? Bio { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public AppUser AppUser { get; set; } = null!;
    public Department? Department { get; set; }
}
