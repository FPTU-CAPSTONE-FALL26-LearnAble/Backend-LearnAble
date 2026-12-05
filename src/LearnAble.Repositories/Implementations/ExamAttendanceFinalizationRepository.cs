using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
// Like the audio worker, attendance maintenance uses an offline context to process all schools.
// This repository is internal to maintenance; HTTP commands use the tenant-scoped room repository.
public sealed class ExamAttendanceFinalizationRepository : ExamRoomOperationRepository, IExamAttendanceFinalizationRepository, IDisposable, IAsyncDisposable
{
    public ExamAttendanceFinalizationRepository(DbContextOptions<LearnAbleDbContext> options) : base(new LearnAbleDbContext(options))
    {
    }

    public Task<List<Guid>> GetDueScheduleIdsAsync(DateTimeOffset now, int take, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AsNoTracking().Where(schedule => schedule.AttendancePolicyVersion == 1 && schedule.AttendanceFinalizedAt == null && schedule.ResultsReleasedAt == null && (schedule.ExamShift.EndsAt <= now || (schedule.Status == ExamScheduleStatus.Closed && schedule.ClosedAt <= now)) && (schedule.Status == ExamScheduleStatus.Published || schedule.Status == ExamScheduleStatus.Open || schedule.Status == ExamScheduleStatus.Closed)).OrderBy(schedule => schedule.ExamShift.EndsAt).ThenBy(schedule => schedule.ExamScheduleId).Select(schedule => schedule.ExamScheduleId).Take(take).ToListAsync(cancellationToken);
    }

    public new Task<IRepositoryTransaction?> BeginOperationAsync(CancellationToken cancellationToken)
    {
        // A failed room is retried from persisted state, never from a previous failed transaction.
        Context.ChangeTracker.Clear();
        return base.BeginOperationAsync(cancellationToken);
    }

    public Task<List<StudentExamSheet>> GetRegisteredSheetsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.Include(sheet => sheet.Enrollment).Where(sheet => sheet.Enrollment.ExamScheduleId == scheduleId && sheet.Enrollment.Status == ExamEnrollmentStatus.Registered).OrderBy(sheet => sheet.EnrollmentId).ToListAsync(cancellationToken);
    }

    public Task<bool> HasMissingSheetsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.AnyAsync(enrollment => enrollment.ExamScheduleId == scheduleId && enrollment.Status == ExamEnrollmentStatus.Registered && !Context.StudentExamSheets.Any(sheet => sheet.EnrollmentId == enrollment.EnrollmentId), cancellationToken);
    }

    public void Dispose()
    {
        Context.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        return Context.DisposeAsync();
    }
}
