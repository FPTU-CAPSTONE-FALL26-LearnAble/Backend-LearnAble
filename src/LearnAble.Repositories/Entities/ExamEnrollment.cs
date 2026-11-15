using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamEnrollment
{
    public Guid EnrollmentId { get; set; } = Guid.NewGuid();
    public Guid ExamScheduleId { get; set; }
    public Guid StudentId { get; set; }
    public int ExtraTimeMinutes { get; set; }
    public string? AccommodationNotes { get; set; }
    public DateTimeOffset? ActivityConsentAt { get; set; }
    public string? ActivityPolicyVersion { get; set; }
    public DateTimeOffset? RecordingConsentAt { get; set; }
    public string? ConsentPolicyVersion { get; set; }
    public DateTimeOffset RegisteredAt { get; set; } = DateTimeOffset.UtcNow;
    public ExamEnrollmentStatus Status { get; set; } = ExamEnrollmentStatus.Registered;
    public ExamSchedule ExamSchedule { get; set; } = null !;
    public StudentProfile Student { get; set; } = null !;
}
