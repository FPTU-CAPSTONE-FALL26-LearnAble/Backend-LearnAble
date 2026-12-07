using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IPracticeSelfPacedRepository
{
    Task<Page<PracticeSession>> ActivitiesAsync(Guid universityId, Guid actor, bool student, string? search, Guid? subjectId, int page, int pageSize, CancellationToken ct);
    Task<PracticeSession?> ActivityAsync(Guid id, CancellationToken ct);
    Task LockActivityAsync(Guid id, bool write, CancellationToken ct);
    Task LockStartAsync(Guid id, Guid studentId, CancellationToken ct);
    Task<bool> EligibleAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<PracticeParticipant?> ParticipantAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<PracticeAttempt?> StartOperationAsync(Guid participantId, Guid operationId, CancellationToken ct);
    Task<PracticeAttempt?> ActiveAsync(Guid participantId, CancellationToken ct);
    Task<int> NextNumberAsync(Guid participantId, CancellationToken ct);
    Task<PracticeAttempt?> AttemptAsync(Guid id, Guid actor, bool student, bool locked, CancellationToken ct);
    Task<Page<PracticeAttemptSummary>> HistoryAsync(Guid activityId, Guid actor, bool student, List<Guid> essayIds, int page, int pageSize, CancellationToken ct);
    Task<PracticeProgressData> ProgressAsync(Guid activityId, Guid studentId, List<Guid> essayIds, CancellationToken ct);
    Task<bool> HasAttemptsAsync(Guid id, CancellationToken ct);
    Task<Dictionary<Guid, Guid>> ActiveIdsAsync(List<Guid> ids, Guid studentId, DateTimeOffset now, CancellationToken ct);
}
