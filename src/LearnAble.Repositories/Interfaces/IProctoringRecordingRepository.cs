using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IProctoringRecordingRepository
{
    Task<IRepositoryTransaction?> BeginWriteAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<IRepositoryTransaction?> BeginRecordingAsync(Guid recordingId, bool reserveAttemptBytes, CancellationToken cancellationToken);
    Task<IRepositoryTransaction?> BeginConsentAsync(CancellationToken cancellationToken);
    Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<ExamEnrollment?> GetEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken);
    Task<ExamAttempt?> GetAttemptByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken);
    Task<bool> IsAssignedInvigilatorAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken);
    Task<ProctoringRecording?> GetRecordingAsync(Guid recordingId, CancellationToken cancellationToken);
    Task<List<ProctoringRecording>> GetRecordingsAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<List<ProctoringRecordingSegment>> GetSegmentsAsync(Guid recordingId, CancellationToken cancellationToken);
    Task<long> GetReservedBytesAsync(Guid attemptId, CancellationToken cancellationToken);
    void AddRecording(ProctoringRecording recording);
    void AddSegment(ProctoringRecordingSegment segment);
    void AddAudit(AuditLog audit);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IProctoringMaintenanceRepository : IProctoringRecordingRepository, IDisposable
{
    Task<List<Guid>> GetDueRecordingsAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);
    void ClearTracking();
}
