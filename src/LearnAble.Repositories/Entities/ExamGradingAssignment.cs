namespace LearnAble.BE.Repositories.Entities;

public class ExamGradingAssignment
{
    public Guid AttemptId { get; set; }
    public Guid LecturerId { get; set; }
    public Guid AssignedBy { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public string? AssignmentNote { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public ExamAttempt Attempt { get; set; } = null!;
    public LecturerProfile Lecturer { get; set; } = null!;
}
