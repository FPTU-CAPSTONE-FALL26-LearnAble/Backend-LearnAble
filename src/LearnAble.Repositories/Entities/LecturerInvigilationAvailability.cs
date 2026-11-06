namespace LearnAble.BE.Repositories.Entities;

public sealed class LecturerInvigilationAvailability
{
    public Guid SlotId { get; set; }
    public Guid LecturerId { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public InvigilationRegistrationSlot Slot { get; set; } = null!;
    public LecturerProfile Lecturer { get; set; } = null!;
}
