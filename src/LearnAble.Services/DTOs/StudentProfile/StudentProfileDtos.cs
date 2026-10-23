using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record StudentProfileDto(
    Guid UserId,
    UserRole UserRole,
    Guid MajorId,
    Guid CurriculumId,
    short IntakeYear,
    short CurrentSemester,
    EnrollmentStatus EnrollmentStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? VoiceCode = null, decimal SpeechRate = 1m, short FontSize = 16, short ZoomPercent = 100,
    ContrastTheme ContrastTheme = ContrastTheme.Default, PreferredInputMethod PreferredInputMethod = PreferredInputMethod.Keyboard,
    bool AudioFeedbackEnabled = true);

public record CreateStudentProfileRequest(
    Guid UserId,
    Guid MajorId,
    Guid CurriculumId,
    short IntakeYear,
    short CurrentSemester);

public record UpdateStudentProfileRequest(short CurrentSemester);
