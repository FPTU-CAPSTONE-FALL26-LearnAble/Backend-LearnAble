namespace LearnAble.BE.Repositories.Entities;

public sealed class CodingJobDispatch
{
    public Guid MessageId { get; set; } = Guid.NewGuid();
    public Guid SubmissionId { get; set; }
    public long StepVersion { get; set; }
    public DateTimeOffset AvailableAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public bool DeadLetter { get; set; }
    public CodingSubmission Submission { get; set; } = null!;
}
