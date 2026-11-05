namespace LearnAble.BE.Services.Interfaces;

public interface IExamAttemptFinalizationService
{
    Task<int> FinalizeExpiredAsync(Guid scheduleId, Guid examinerId, CancellationToken cancellationToken);
}
