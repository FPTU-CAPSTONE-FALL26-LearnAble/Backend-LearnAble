using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Interfaces;

public sealed record ActivityLogFilter(ExamActivityEventType? EventType, Guid? SessionId, long? FromOffsetMs,
    long? ToOffsetMs, DateTimeOffset AsOfReceivedAt, int Page, int PageSize);
public sealed record ActivitySequence(Guid SessionId, long SequenceNumber, ExamActivityEventType EventType);
public sealed record ActivityVideoReference(Guid RecordingId, int SequenceNumber, DateTimeOffset StartedAt,
    long StartedOffsetMs, long DurationMs, DateTimeOffset ExpiresAt, bool Ready, bool Deleted);

public interface IExamActivityRepository
{
    Task<bool> IsAssignedInvigilatorAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken);
    Task<IRepositoryTransaction?> BeginConsentAsync(CancellationToken cancellationToken);
    Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<ExamEnrollment?> GetEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken);
    Task<ExamAttempt?> GetAttemptByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken);
    void AddAudit(AuditLog audit);
    Task<IRepositoryTransaction?> BeginWriteAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<List<ExamActivitySession>> GetSessionsAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<List<ExamActivityLog>> GetDuplicatesAsync(Guid attemptId, Guid sessionId, List<Guid> eventIds, List<long> sequences, CancellationToken cancellationToken);
    Task<int> CountAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<HashSet<Guid>> GetQuestionIdsAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<(List<ExamActivityLog> Items, int TotalCount)> QueryAsync(Guid attemptId, ActivityLogFilter filter, CancellationToken cancellationToken);
    Task<List<ActivitySequence>> GetSequencesAsync(Guid attemptId, DateTimeOffset asOf, CancellationToken cancellationToken);
    Task<List<ActivityVideoReference>> GetVideoReferencesAsync(Guid attemptId, CancellationToken cancellationToken);
    void AddSession(ExamActivitySession session);
    void AddEvents(IEnumerable<ExamActivityLog> events);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IExamActivityMaintenanceRepository : IDisposable
{
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
