using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamSubject
{
    public Guid ExamSubjectId { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public Guid ExamTypeId { get; set; }
    public Guid SemesterId { get; set; }
    public Guid CreatedBy { get; set; }
    public string Purpose { get; set; } = "Legacy";
    public bool RequiresSealing { get; set; }
    public string Name { get; set; } = "";
    public string? Instructions { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public decimal PassScore { get; set; }
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public ExamScoringPolicy ScoringPolicy { get; set; } = ExamScoringPolicy.AllOrNothing;
    public bool CameraRequired { get; set; }
    public CameraUnavailablePolicy CameraUnavailablePolicy { get; set; } = CameraUnavailablePolicy.Block;
    public int RecordingRetentionDays { get; set; }
    public int MaxAttempts { get; set; } = 1;
    public ExamSubjectStatus Status { get; set; } = ExamSubjectStatus.Draft;
    public DateTimeOffset? ResultsReleasedAt { get; set; }
    public Guid? ResultsReleasedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public uint RowVersion { get; set; }
    public Subject Subject { get; set; } = null !;
    public Semester Semester { get; set; } = null !;
    public ExamType ExamType { get; set; } = null !;
}
