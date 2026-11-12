namespace LearnAble.BE.Services.Interfaces;
public interface IExamAttendanceFinalizationService
{
    Task FinalizeAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task FinalizeDueAsync(CancellationToken cancellationToken);
}
