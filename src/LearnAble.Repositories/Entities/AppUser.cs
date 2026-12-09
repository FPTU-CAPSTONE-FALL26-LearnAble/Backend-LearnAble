using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class AppUser
{
    public bool MustChangePassword { get; set; }
    public long SecurityVersion { get; set; }
    public Guid? ActiveSessionId { get; set; }
    public Guid Revision { get; set; }

    public Guid UserId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public string UserCode { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public UserRole Role { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Active;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public University University { get; set; } = null!;
    public LecturerProfile? LecturerProfile { get; set; }
    public StudentProfile? StudentProfile { get; set; }
    public UserPhoto? Photo { get; set; }
    public ICollection<Curriculum> ApprovedCurriculums { get; set; } = new List<Curriculum>();
    public ICollection<LearningMaterial> UploadedLearningMaterials { get; set; } = new List<LearningMaterial>();
    public ICollection<Question> CreatedQuestions { get; set; } = new List<Question>();
}
