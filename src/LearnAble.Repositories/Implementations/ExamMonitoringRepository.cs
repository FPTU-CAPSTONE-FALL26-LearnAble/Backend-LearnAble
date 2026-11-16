using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamMonitoringRepository(LearnAbleDbContext context) : IExamMonitoringRepository
{
    public async Task<IRepositoryTransaction?> LockAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (!context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM exam_attempt WHERE attempt_id = {attemptId} FOR UPDATE", cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamAttemptMonitoringState?> GetStateAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        return context.Set<ExamAttemptMonitoringState>().SingleOrDefaultAsync(state => state.AttemptId == attemptId, cancellationToken);
    }

    public void Add(ExamAttemptMonitoringState state)
    {
        context.Set<ExamAttemptMonitoringState>().Add(state);
    }

    public async Task RecoverSignalAsync(Guid attemptId, DateTimeOffset receivedAt, CancellationToken token)
    {
        var incident = await context.Set<ExamAttemptSignalIncident>().SingleOrDefaultAsync(item =>
            item.AttemptId == attemptId && item.RecoveredAt == null && item.EndedAt == null, token);
        if (incident is not null && receivedAt > incident.LastSeenAt)
        {
            incident.RecoveredAt = receivedAt;
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ExamMonitoringRow>> ListAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var rows = await (from enrollment in context.ExamEnrollments.AsNoTracking()
            where enrollment.ExamScheduleId == scheduleId && enrollment.Status == ExamEnrollmentStatus.Registered
            join sheet in context.StudentExamSheets on enrollment.EnrollmentId equals sheet.EnrollmentId into sheets
            from sheet in sheets.DefaultIfEmpty()
            join attempt in context.ExamAttempts on enrollment.EnrollmentId equals attempt.EnrollmentId into attempts
            from attempt in attempts.DefaultIfEmpty()
            join state in context.Set<ExamAttemptMonitoringState>() on attempt.AttemptId equals state.AttemptId into states
            from state in states.DefaultIfEmpty()
            orderby enrollment.Student.AppUser.UserCode
            select new
            {
                enrollment.EnrollmentId, enrollment.StudentId, enrollment.Student.AppUser.UserCode,
                enrollment.Student.AppUser.FullName, SeatCode = sheet == null ? null : sheet.Seat.SeatCode,
                Attendance = sheet == null ? ExamAttendanceStatus.NotCheckedIn : sheet.AttendanceStatus,
                AttemptId = attempt == null ? (Guid?)null : attempt.AttemptId,
                Status = attempt == null ? (ExamAttemptStatus?)null : attempt.Status,
                Deadline = attempt == null ? (DateTimeOffset?)null : attempt.DeadlineAt,
                Total = attempt == null ? 0 : attempt.Questions.Count,
                LastSeen = state == null ? (DateTimeOffset?)null : state.LastSeenAt,
                Camera = state == null ? null : state.CameraStatus,
                Video = context.Set<ProctoringRecordingSegment>().Where(segment => segment.Recording.AttemptId == attempt.AttemptId &&
                    segment.Status == ProctoringSegmentStatus.Ready && segment.DeletedAt == null && segment.Recording.DeletedAt == null)
                    .Max(segment => segment.VerifiedAt)
            }).ToListAsync(cancellationToken);
        return rows.Select(row => new ExamMonitoringRow(row.EnrollmentId, row.StudentId, row.UserCode, row.FullName,
            row.SeatCode, row.Attendance.ToString(), row.AttemptId, row.Status?.ToString() ?? "NotStarted", row.Deadline,
            row.Total, row.LastSeen, row.Camera, row.Video)).ToList();
    }

    public async Task<List<(Guid AttemptId, string Payload)>> AnswersAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var answers = await context.Set<AttemptAnswer>().AsNoTracking()
            .Where(answer => answer.Question.Attempt.Enrollment.ExamScheduleId == scheduleId)
            .Select(answer => new { answer.AttemptId, answer.AnswerPayload }).ToListAsync(cancellationToken);
        return answers.Select(answer => (answer.AttemptId, answer.AnswerPayload)).ToList();
    }
}
