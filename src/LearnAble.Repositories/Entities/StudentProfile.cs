using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class StudentProfile
{
    public StudentPhoto? Photo { get; set; }
    public Guid AcademicRevision { get; set; }

    public Guid UserId { get; set; }
    public UserRole UserRole { get; set; } = UserRole.Student;
    public Guid MajorId { get; set; }
    public Guid CurriculumId { get; set; }
    public string? VoiceCode { get; set; }
    public decimal SpeechRate { get; set; } = 1.0m;
    public short FontSize { get; set; } = 16;
    public short ZoomPercent { get; set; } = 100;
    public ContrastTheme ContrastTheme { get; set; } = ContrastTheme.Default;
    public PreferredInputMethod PreferredInputMethod { get; set; } = PreferredInputMethod.Keyboard;
    public bool AudioFeedbackEnabled { get; set; } = true;
    public short IntakeYear { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; } = EnrollmentStatus.Studying;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public AppUser AppUser { get; set; } = null!;
    public Major Major { get; set; } = null!;
    public Curriculum Curriculum { get; set; } = null!;
}
