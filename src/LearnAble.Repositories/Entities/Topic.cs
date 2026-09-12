namespace LearnAble.BE.Repositories.Entities;

public class Topic
{
    public Guid TopicId { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public Guid? SyllabusId { get; set; }
    public string? TopicCode { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public short DisplayOrder { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Subject Subject { get; set; } = null!;
    public Syllabus? Syllabus { get; set; }
    public ICollection<LearningMaterial> LearningMaterials { get; set; } = new List<LearningMaterial>();
    public ICollection<Question> Questions { get; set; } = new List<Question>();
}
