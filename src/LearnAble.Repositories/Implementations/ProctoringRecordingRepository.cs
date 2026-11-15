using System.Data;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class ProctoringRecordingRepository : GenericRepository<ProctoringRecording>, IProctoringRecordingRepository
{
    public ProctoringRecordingRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            if (Context.Database.IsNpgsql())
            {
                // Share the attempt lock with answer submission and deadline/extension operations.
                await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_attempt WHERE attempt_id = {attemptId} FOR UPDATE", cancellationToken);
            }
            foreach (var entry in Context.ChangeTracker.Entries()
                .Where(entry => entry.State == EntityState.Unchanged && entry.Entity is ProctoringRecording or ProctoringRecordingSegment).ToList())
            {
                await entry.ReloadAsync(cancellationToken);
            }
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<IRepositoryTransaction?> BeginRecordingAsync(Guid recordingId, bool reserveAttemptBytes, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            if (Context.Database.IsNpgsql())
            {
                // Video I/O locks only this recording, so submission never waits for a storage transfer.
                await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM proctoring_recording WHERE recording_id = {recordingId} FOR UPDATE", cancellationToken);
                if (reserveAttemptBytes)
                {
                    await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_attempt WHERE attempt_id = (SELECT attempt_id FROM proctoring_recording WHERE recording_id = {recordingId}) FOR UPDATE", cancellationToken);
                }
            }
            foreach (var entry in Context.ChangeTracker.Entries()
                .Where(entry => entry.State == EntityState.Unchanged && entry.Entity is ProctoringRecording or ProctoringRecordingSegment).ToList())
            {
                await entry.ReloadAsync(cancellationToken);
            }
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<IRepositoryTransaction?> BeginConsentAsync(CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AsNoTracking()
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .SingleOrDefaultAsync(attempt => attempt.AttemptId == attemptId, cancellationToken);
    }

    public Task<ExamEnrollment?> GetEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.Include(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamSubject).ThenInclude(exam => exam.Subject)
            .Include(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamShift)
            .SingleOrDefaultAsync(enrollment => enrollment.ExamScheduleId == scheduleId && enrollment.StudentId == studentId, cancellationToken);
    }

    public async Task<ExamAttempt?> GetAttemptByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var id = await Context.ExamAttempts.AsNoTracking().Where(attempt => attempt.EnrollmentId == enrollmentId)
            .Select(attempt => (Guid?)attempt.AttemptId).SingleOrDefaultAsync(cancellationToken);
        return id.HasValue ? await GetAttemptAsync(id.Value, cancellationToken) : null;
    }

    public Task<bool> IsAssignedInvigilatorAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.AnyAsync(assignment => assignment.ExamScheduleId == scheduleId &&
            assignment.LecturerId == lecturerId && assignment.Status == InvigilatorAssignmentStatus.Assigned &&
            assignment.Lecturer.AppUser.Status == UserStatus.Active, cancellationToken);
    }

    public Task<ProctoringRecording?> GetRecordingAsync(Guid recordingId, CancellationToken cancellationToken)
    {
        return Context.ProctoringRecordings.SingleOrDefaultAsync(recording => recording.RecordingId == recordingId, cancellationToken);
    }

    public Task<List<ProctoringRecording>> GetRecordingsAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return Context.ProctoringRecordings.Where(recording => recording.AttemptId == attemptId)
            .OrderBy(recording => recording.StartedAt).ThenBy(recording => recording.RecordingId).ToListAsync(cancellationToken);
    }

    public Task<List<ProctoringRecordingSegment>> GetSegmentsAsync(Guid recordingId, CancellationToken cancellationToken)
    {
        return Context.ProctoringRecordingSegments.Where(segment => segment.RecordingId == recordingId)
            .OrderBy(segment => segment.SequenceNumber).ToListAsync(cancellationToken);
    }

    public async Task<long> GetReservedBytesAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return await Context.ProctoringRecordingSegments.Where(segment => segment.Recording.AttemptId == attemptId)
            .SumAsync(segment => (long?)segment.ExpectedSizeBytes, cancellationToken) ?? 0;
    }

    public void AddRecording(ProctoringRecording recording)
    {
        Context.ProctoringRecordings.Add(recording);
    }

    public void AddSegment(ProctoringRecordingSegment segment)
    {
        Context.ProctoringRecordingSegments.Add(segment);
    }

    public void AddAudit(AuditLog audit)
    {
        Context.AuditLogs.Add(audit);
    }
}
