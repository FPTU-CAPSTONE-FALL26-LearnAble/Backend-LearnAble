using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

// Explicit offline context: HTTP repositories retain tenant filters; only the hosted maintenance service uses this binding.
public sealed class ProctoringMaintenanceRepository : ProctoringRecordingRepository, IProctoringMaintenanceRepository
{
    public ProctoringMaintenanceRepository(DbContextOptions<LearnAbleDbContext> options) : base(new LearnAbleDbContext(options))
    {
    }

    public Task<List<Guid>> GetDueRecordingsAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken)
    {
        var cleanupCutoff = now.AddMinutes(-1);
        return Context.ProctoringRecordings.Where(recording => recording.Status != ProctoringRecordingStatus.Deleted &&
            (recording.ExpiresAt <= now ||
             ((recording.Status == ProctoringRecordingStatus.Recording || recording.Status == ProctoringRecordingStatus.Finalizing) &&
                (recording.Attempt.SubmittedAt ??
                 (recording.Attempt.Status == ExamAttemptStatus.Cancelled && recording.Attempt.FinalizedAt < recording.Attempt.DeadlineAt
                     ? recording.Attempt.FinalizedAt : null) ?? recording.Attempt.DeadlineAt).AddSeconds(recording.Attempt.RecordingUploadGraceSeconds) <= now) ||
             Context.ProctoringRecordingSegments.Any(segment => segment.RecordingId == recording.RecordingId &&
                segment.UploadDeletedAt == null && segment.UploadUrlExpiresAt <= cleanupCutoff &&
                (segment.Status == ProctoringSegmentStatus.Ready ||
                 (recording.Attempt.SubmittedAt ??
                 (recording.Attempt.Status == ExamAttemptStatus.Cancelled && recording.Attempt.FinalizedAt < recording.Attempt.DeadlineAt
                     ? recording.Attempt.FinalizedAt : null) ?? recording.Attempt.DeadlineAt).AddSeconds(recording.Attempt.RecordingUploadGraceSeconds) <= now))))
            .OrderBy(recording => recording.ExpiresAt).ThenBy(recording => recording.RecordingId)
            .Select(recording => recording.RecordingId).Take(batchSize).ToListAsync(cancellationToken);
    }

    public void ClearTracking()
    {
        Context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        Context.Dispose();
    }
}
