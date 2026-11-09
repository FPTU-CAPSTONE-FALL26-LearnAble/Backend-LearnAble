using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class UniversityExamPolicy
{
    public Guid UniversityId { get; set; }
    public int DefaultDurationMinutes { get; set; } = 60;
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public ExamScoringPolicy ScoringPolicy { get; set; }
    public bool CameraRequired { get; set; }
    public CameraUnavailablePolicy CameraUnavailablePolicy { get; set; }
    public Guid Revision { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public University University { get; set; } = null!;
    public AppUser UpdatedByUser { get; set; } = null!;
}
