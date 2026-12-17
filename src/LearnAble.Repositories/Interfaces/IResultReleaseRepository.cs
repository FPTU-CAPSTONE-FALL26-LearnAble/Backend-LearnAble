using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IResultReleaseRepository
{
    Task StageOfficialAsync(ExamSchedule schedule, CancellationToken ct);
    Task StagePracticeAsync(PracticeSession session, Guid actorId, CancellationToken ct);
}

public interface IResultReleaseWorkerRepository
{
    Task<List<ResultReleaseDelivery>> DueAsync(string channel, DateTimeOffset now, bool includeFailed, CancellationToken ct);
    Task MarkPublishedAsync(Guid id, int attempt, DateTimeOffset now, CancellationToken ct);
    Task<ResultReleaseDelivery?> ClaimAsync(Guid id, int attempt, DateTimeOffset now, CancellationToken ct);
    Task<AppUser?> RecipientAsync(ResultReleaseDelivery delivery, CancellationToken ct);
    Task SaveNotificationAsync(ResultReleaseDelivery delivery, string title, string content, string url, DateTimeOffset now, CancellationToken ct);
    Task CompleteAsync(ResultReleaseDelivery delivery, string status, string? reason, string? providerId, DateTimeOffset now, CancellationToken ct);
}
