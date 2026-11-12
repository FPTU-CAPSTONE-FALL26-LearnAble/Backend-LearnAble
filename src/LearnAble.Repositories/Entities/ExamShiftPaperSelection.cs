namespace LearnAble.BE.Repositories.Entities;
public sealed class ExamShiftPaperSelection
{
    public Guid SelectionId { get; set; } = Guid.NewGuid();
    public Guid ExamShiftId { get; set; }
    public ExamShift ExamShift { get; set; } = null !;
    public Guid PaperVersionId { get; set; }
    public ExamPaperVersion PaperVersion { get; set; } = null !;
    public Guid SelectedBy { get; set; }
    public Guid OperationId { get; set; }
    public DateTimeOffset SelectedAt { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
