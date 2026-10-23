using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamRoom
{
    public Guid ExamRoomId { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public string RoomCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Building { get; set; }
    public int? Floor { get; set; }
    public bool IsActive { get; set; } = true;
    public University University { get; set; } = null !;
}
