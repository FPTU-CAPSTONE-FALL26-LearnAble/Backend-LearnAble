using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;

public class CourseSection
{
    public Guid SectionId { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public Guid SemesterId { get; set; }
    public Guid? LecturerId { get; set; }
    public UserRole LecturerRole { get; set; } = UserRole.Lecturer;
    public string SectionCode { get; set; } = string.Empty;
    public short? Capacity { get; set; }
    public CourseSectionStatus Status { get; set; } = CourseSectionStatus.Open;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Subject Subject { get; set; } = null!;
    public Semester Semester { get; set; } = null!;
    public AppUser? Lecturer { get; set; }
}
