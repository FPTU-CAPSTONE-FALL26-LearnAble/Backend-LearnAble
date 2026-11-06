namespace LearnAble.BE.Services.Interfaces;

public interface IExamScheduleNotificationService
{
    // Stages entities only; the caller owns the scheduling transaction and SaveChanges.
    Task StagePublishedAsync(Guid scheduleId, bool newlyPublished, CancellationToken ct);
}
