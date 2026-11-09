using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class Curriculum
{
    public Guid SubjectsRevision { get; set; }

    public Guid CurriculumId { get; set; } = Guid.NewGuid();
    public Guid MajorId { get; set; }
    public string CurriculumCode { get; set; } = string.Empty;
    public string CurriculumName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
    public short IntakeYear { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public CurriculumStatus Status { get; set; } = CurriculumStatus.Draft;
    public Guid? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Major Major { get; set; } = null!;
    public AppUser? ApprovedByUser { get; set; }
    public ICollection<StudentProfile> StudentProfiles { get; set; } = new List<StudentProfile>();
}
