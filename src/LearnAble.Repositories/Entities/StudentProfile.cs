using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class StudentProfile
{
    public Guid StudentProfileId { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public UserRole UserRole { get; set; } = UserRole.Student;
    public Guid MajorId { get; set; }
    public Guid? SpecializationId { get; set; }
    public Guid CurriculumId { get; set; }
    public short IntakeYear { get; set; }
    public short CurrentSemester { get; set; } = 1;
    public EnrollmentStatus EnrollmentStatus { get; set; } = EnrollmentStatus.Studying;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public AppUser AppUser { get; set; } = null!;
    public Major Major { get; set; } = null!;
    public Specialization? Specialization { get; set; }
    public Curriculum Curriculum { get; set; } = null!;
}
