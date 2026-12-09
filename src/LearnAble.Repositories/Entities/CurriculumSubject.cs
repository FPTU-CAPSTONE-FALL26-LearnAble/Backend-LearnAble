namespace LearnAble.BE.Repositories.Entities;

public class CurriculumSubject
{
    public Guid CurriculumId { get; set; }
    public Guid SubjectId { get; set; }
    public short? SuggestedSemester { get; set; }
    public Curriculum Curriculum { get; set; } = null!;
    public Subject Subject { get; set; } = null!;
}
