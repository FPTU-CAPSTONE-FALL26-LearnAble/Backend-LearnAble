using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamType
{
    public Guid UniversityId { get; set; }
    public University University { get; set; } = null!;
    public Guid ExamTypeId { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
