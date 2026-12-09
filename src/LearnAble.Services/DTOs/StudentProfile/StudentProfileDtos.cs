using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record StudentProfileDto(
    Guid UserId,
    UserRole UserRole,
    Guid MajorId,
    Guid CurriculumId,
    short IntakeYear,
    EnrollmentStatus EnrollmentStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? VoiceCode = null,
    decimal SpeechRate = 1m,
    short FontSize = 16,
    short ZoomPercent = 100,
    ContrastTheme ContrastTheme = ContrastTheme.Default,
    PreferredInputMethod PreferredInputMethod = PreferredInputMethod.Keyboard,
    bool AudioFeedbackEnabled = true,
    Guid AcademicRevision = default,
    bool HasPhoto = false,
    Guid? PhotoRevision = null
);
public record CreateStudentProfileRequest(Guid UserId, Guid MajorId, Guid CurriculumId, short? IntakeYear);
