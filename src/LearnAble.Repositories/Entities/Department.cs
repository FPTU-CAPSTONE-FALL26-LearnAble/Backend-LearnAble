namespace LearnAble.BE.Repositories.Entities;

public class Department
{
    public Guid DepartmentId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public University University { get; set; } = null!;
    public ICollection<Major> Majors { get; set; } = new List<Major>();
    public ICollection<Subject> Subjects { get; set; } = new List<Subject>();
    public ICollection<LecturerProfile> LecturerProfiles { get; set; } = new List<LecturerProfile>();
}
