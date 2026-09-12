namespace LearnAble.BE.Repositories.Entities;

public class Specialization
{
    public Guid SpecializationId { get; set; } = Guid.NewGuid();
    public Guid MajorId { get; set; }
    public string SpecializationCode { get; set; } = string.Empty;
    public string SpecializationName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Major Major { get; set; } = null!;
    public ICollection<StudentProfile> StudentProfiles { get; set; } = new List<StudentProfile>();
}
