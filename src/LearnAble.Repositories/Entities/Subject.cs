namespace LearnAble.BE.Repositories.Entities;

public class Subject
{
    public Guid SubjectId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectNameEn { get; set; } = string.Empty;
    public string? SubjectNameVi { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public University University { get; set; } = null!;
    public Department? Department { get; set; }
    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
    public ICollection<CourseSection> CourseSections { get; set; } = new List<CourseSection>();
}
