using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

// Explicit offline maintenance context: HTTP requests never receive this unscoped context.
public sealed class ExamSignalRepository : IExamSignalRepository, IAsyncDisposable
{
    private readonly LearnAbleDbContext _context;
    private readonly ExamIntegrityRepository _integrity;
    public ExamSignalRepository(DbContextOptions<LearnAbleDbContext> options)
    {
        _context = new LearnAbleDbContext(options);
        _integrity = new ExamIntegrityRepository(_context);
    }

    public async Task<List<Guid>> CandidatesAsync(DateTimeOffset cutoff, DateTimeOffset healthySince, DateTimeOffset now, CancellationToken token)
    {
        var open = _context.Set<ExamAttemptSignalIncident>().Where(item => item.RecoveredAt == null && item.EndedAt == null &&
            (_context.Set<ExamAttemptMonitoringState>().Any(state => state.AttemptId == item.AttemptId && state.LastSeenAt > item.LastSeenAt) ||
             item.Attempt.Status != ExamAttemptStatus.Active || item.Attempt.DeadlineAt <= now ||
             item.Attempt.Enrollment.Status != ExamEnrollmentStatus.Registered || item.Attempt.Enrollment.ExamSchedule.Status != ExamScheduleStatus.Open))
            .Select(item => item.AttemptId);
        return await _context.Set<ExamAttemptMonitoringState>().Where(state => open.Contains(state.AttemptId) ||
            (state.LastSeenAt >= healthySince && state.LastSeenAt <= cutoff && state.Attempt.Status == ExamAttemptStatus.Active &&
             state.Attempt.DeadlineAt > now && state.Attempt.Enrollment.Status == ExamEnrollmentStatus.Registered &&
             state.Attempt.Enrollment.ExamSchedule.Status == ExamScheduleStatus.Open &&
             !_context.Set<ExamAttemptSignalIncident>().Any(item => item.AttemptId == state.AttemptId && item.LastSeenAt == state.LastSeenAt)))
            .OrderBy(state => state.LastSeenAt).ThenBy(state => state.AttemptId).Select(state => state.AttemptId).Take(100).ToListAsync(token);
    }

    public async Task<IRepositoryTransaction?> BeginAsync(Guid attemptId, CancellationToken token)
    {
        _context.ChangeTracker.Clear();
        var scheduleId = await _context.ExamAttempts.Where(attempt => attempt.AttemptId == attemptId).Select(attempt => attempt.Enrollment.ExamScheduleId).SingleAsync(token);
        return await _integrity.BeginWriteAsync(scheduleId, attemptId, token);
    }
    public Task<ExamAttempt?> AttemptAsync(Guid attemptId, CancellationToken token) => _integrity.GetAttemptAsync(attemptId, true, token);
    public Task<ExamAttemptMonitoringState?> StateAsync(Guid attemptId, CancellationToken token) => _context.Set<ExamAttemptMonitoringState>().SingleOrDefaultAsync(state => state.AttemptId == attemptId, token);
    public Task<ExamAttemptSignalIncident?> OpenIncidentAsync(Guid attemptId, CancellationToken token) => _context.Set<ExamAttemptSignalIncident>().SingleOrDefaultAsync(item => item.AttemptId == attemptId && item.RecoveredAt == null && item.EndedAt == null, token);
    public async Task<bool> GradingStartedAsync(Guid attemptId, CancellationToken token)
    {
        return await _context.ExamResults.AnyAsync(result => result.AttemptId == attemptId, token) ||
            await _context.Set<ExamGradingAssignment>().AnyAsync(assignment => assignment.AttemptId == attemptId, token);
    }
    public void AddIncident(ExamAttemptSignalIncident incident) => _context.Add(incident);
    public void AddReview(ExamAttemptIntegrityReview review) => _context.Add(review);
    public void AddEvent(ExamAttemptIntegrityEvent entry) => _context.Add(entry);
    public async Task SaveAsync(CancellationToken token)
    {
        await _context.SaveChangesAsync(token);
    }
    public ValueTask DisposeAsync() => _context.DisposeAsync();
}
