using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class RoomSeat
{
    public Guid SeatId { get; set; } = Guid.NewGuid();
    public Guid ExamRoomId { get; set; }
    public string SeatCode { get; set; } = "";
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool HasComputer { get; set; }
    public bool HasCamera { get; set; }
    public string? Notes { get; set; }
    public ExamRoom ExamRoom { get; set; } = null !;
}
