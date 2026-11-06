namespace LearnAble.BE.Repositories.Entities;

public sealed class InvigilationRegistrationSlot
{
    public Guid SlotId { get; set; } = Guid.NewGuid();
    public Guid PeriodId { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public InvigilationRegistrationPeriod Period { get; set; } = null!;
}
