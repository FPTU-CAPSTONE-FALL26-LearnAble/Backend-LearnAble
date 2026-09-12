using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class Syllabus
{
    public Guid SyllabusId { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public Guid? CreatedBy { get; set; }
    public UserRole AuthorRole { get; set; } = UserRole.Lecturer;
    public string SyllabusCode { get; set; } = string.Empty;
    public string SyllabusName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Subject Subject { get; set; } = null!;
    public AppUser? CreatedByUser { get; set; }
    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
}
