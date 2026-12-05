using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public class StudentProfileResponseModel
{
    public string? VoiceCode { get; set; }
    public decimal SpeechRate { get; set; } = 1.0m;
    public short FontSize { get; set; } = 16;
    public short ZoomPercent { get; set; } = 100;
    public ContrastTheme ContrastTheme { get; set; } = ContrastTheme.Default;
    public PreferredInputMethod PreferredInputMethod { get; set; } = PreferredInputMethod.Keyboard;
    public bool AudioFeedbackEnabled { get; set; } = true;
    public string UserRole { get; set; } = string.Empty;
    public bool HasPhoto { get; set; }
    public Guid? PhotoRevision { get; set; }
    public Guid AcademicRevision { get; set; }
    public Guid UserId { get; set; }
    public Guid MajorId { get; set; }
    public Guid CurriculumId { get; set; }
    public short IntakeYear { get; set; }
    public string EnrollmentStatus { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
