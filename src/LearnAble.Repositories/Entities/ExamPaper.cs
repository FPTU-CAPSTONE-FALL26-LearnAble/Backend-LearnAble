using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;
public class ExamPaper
{
    public Guid ExamPaperId { get; set; } = Guid.NewGuid();
    public Guid ExamSubjectId { get; set; }
    public string PaperCode { get; set; } = "";
    public string? Scenario { get; set; }
    public string? Instructions { get; set; }
    public bool PreserveQuestionOrder { get; set; }
    public string? ScenarioSnapshot { get; set; }
    public string Name { get; set; } = "";
    public int Version { get; set; } = 1;
    public ExamPaperStatus Status { get; set; } = ExamPaperStatus.Draft;
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public uint RowVersion { get; set; }
    public ExamSubject ExamSubject { get; set; } = null!;
    public ICollection<ExamQuestion> Questions { get; set; } = new List<ExamQuestion>();
}
