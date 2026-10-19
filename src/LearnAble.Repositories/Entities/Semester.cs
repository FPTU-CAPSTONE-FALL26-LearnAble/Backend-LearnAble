using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class Semester
{
    public Guid SemesterId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public string SemesterCode { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public SemesterStatus Status { get; set; } = SemesterStatus.Planned;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public University University { get; set; } = null!;
    public ICollection<CourseSection> CourseSections { get; set; } = new List<CourseSection>();
}
