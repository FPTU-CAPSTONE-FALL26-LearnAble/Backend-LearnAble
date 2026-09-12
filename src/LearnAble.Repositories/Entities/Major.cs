namespace LearnAble.BE.Repositories.Entities;

public class Major
{
    public Guid MajorId { get; set; } = Guid.NewGuid();
    public Guid DepartmentId { get; set; }
    public string MajorCode { get; set; } = string.Empty;
    public string MajorName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Department Department { get; set; } = null!;
    public ICollection<Specialization> Specializations { get; set; } = new List<Specialization>();
    public ICollection<Curriculum> Curriculums { get; set; } = new List<Curriculum>();
    public ICollection<StudentProfile> StudentProfiles { get; set; } = new List<StudentProfile>();
}
