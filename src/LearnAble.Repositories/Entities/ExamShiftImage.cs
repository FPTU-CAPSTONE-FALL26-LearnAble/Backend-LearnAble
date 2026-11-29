namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamShiftImage
{
    public Guid ExamShiftId { get; set; }
    public ExamShift ExamShift { get; set; } = null!;
    public string Bucket { get; set; } = "";
    public string ObjectKey { get; set; } = "";
}
