using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public class University
{
    public Guid UniversityId { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Website { get; set; }
    public string Subdomain { get; set; } = string.Empty;
    public string EmailDomain { get; set; } = string.Empty;
    public string Timezone { get; set; } = "Asia/Ho_Chi_Minh";
    public string? LogoUrl { get; set; }
    public string? PrimaryColor { get; set; }
    public UniversityStatus Status { get; set; } = UniversityStatus.Active;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Department> Departments { get; set; } = new List<Department>();
    public ICollection<Subject> Subjects { get; set; } = new List<Subject>();
    public ICollection<AppUser> Users { get; set; } = new List<AppUser>();
    public ICollection<Semester> Semesters { get; set; } = new List<Semester>();
}
