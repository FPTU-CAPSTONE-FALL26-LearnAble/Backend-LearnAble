using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamShiftLifecycleRepository : IExamShiftLifecycleRepository
{
    private readonly LearnAbleDbContext _context;

    public ExamShiftLifecycleRepository(LearnAbleDbContext context)
    {
        _context = context;
    }

    public Task<ExamShift?> GetShiftAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return _context.ExamShifts
            .Include(shift => shift.ExamRoom)
            .Include(shift => shift.SharedExamSubject)
            .ThenInclude(exam => exam!.Subject)
            .SingleOrDefaultAsync(shift => shift.ExamShiftId == shiftId, cancellationToken);
    }

    public Task<List<ExamSchedule>> GetSchedulesAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return _context.ExamSchedules
            .Include(schedule => schedule.Room)
            .Include(schedule => schedule.ExamShift)
            .ThenInclude(shift => shift.ExamRoom)
            .Include(schedule => schedule.ExamSubject)
            .ThenInclude(exam => exam.Subject)
            .Where(schedule => schedule.ExamShiftId == shiftId)
            .OrderBy(schedule => schedule.ExamScheduleId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasImageAsync(Guid shiftId, CancellationToken cancellationToken) =>
        _context.Set<ExamShiftImage>().AnyAsync(image => image.ExamShiftId == shiftId, cancellationToken);

    public Task<ExamShiftImage?> GetImageAsync(Guid shiftId, CancellationToken cancellationToken) =>
        _context.Set<ExamShiftImage>().SingleOrDefaultAsync(image => image.ExamShiftId == shiftId, cancellationToken);

    public void AddImage(ExamShiftImage image) => _context.Add(image);

    public void RemoveImage(ExamShiftImage image) => _context.Remove(image);

    public Task<List<ExamAttempt>> GetActiveAttemptsAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return _context.ExamAttempts
            .Where(attempt => attempt.Enrollment.ExamSchedule.ExamShiftId == shiftId &&
                attempt.Status == ExamAttemptStatus.Active)
            .OrderBy(attempt => attempt.AttemptId)
            .ToListAsync(cancellationToken);
    }

    public Task<List<ExamShiftPaperSelection>> GetPaperSelectionsAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return _context.Set<ExamShiftPaperSelection>()
            .Include(selection => selection.PaperVersion)
            .Where(selection => selection.ExamShiftId == shiftId)
            .ToListAsync(cancellationToken);
    }

    public Task<decimal?> GetReferenceTotalScoreAsync(Guid examSubjectId, CancellationToken cancellationToken)
    {
        return _context.Set<ExamPaperVersion>()
            .Where(version => version.ExamPaper.ExamSubjectId == examSubjectId)
            .OrderByDescending(version => version.VersionNumber)
            .Select(version => (decimal?)version.TotalScore)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<List<ExamPaperVersion>> GetAvailablePaperVersionsAsync(
        CompatibleExamPaperFilter filter,
        CancellationToken cancellationToken)
    {
        return _context.Set<ExamPaperVersion>()
            .Include(version => version.ExamPaper)
            .ThenInclude(paper => paper.ExamSubject)
            .Where(version =>
                version.UniversityId == filter.UniversityId &&
                version.Status == PaperVersionStatus.Available &&
                version.PublishedToPoolAt != null &&
                version.TotalScore == filter.TotalScore &&
                version.ExamPaper.ExamSubject.SubjectId == filter.SubjectId &&
                version.ExamPaper.ExamSubject.ExamTypeId == filter.ExamTypeId &&
                version.ExamPaper.ExamSubject.SemesterId == filter.SemesterId &&
                version.ExamPaper.ExamSubject.DurationMinutes == filter.DurationMinutes &&
                version.ExamPaper.ExamSubject.PassScore == filter.PassScore &&
                version.ExamPaper.ExamSubject.ScoringPolicy == filter.ScoringPolicy &&
                version.ExamPaper.ExamSubject.ShuffleQuestions == filter.ShuffleQuestions &&
                version.ExamPaper.ExamSubject.ShuffleOptions == filter.ShuffleOptions &&
                version.ExamPaper.ExamSubject.CameraRequired == filter.CameraRequired &&
                version.ExamPaper.ExamSubject.CameraUnavailablePolicy == filter.CameraUnavailablePolicy)
            .Where(version => !_context.Set<ExamShiftPaperSelection>().Any(selection =>
                selection.PaperVersionId == version.PaperVersionId &&
                (selection.ReleasedAt == null || selection.ConsumedAt != null)))
            .OrderBy(version => version.PaperVersionId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasRoomConflictAsync(
        Guid roomId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        Guid? excludedShiftId,
        CancellationToken cancellationToken)
    {
        return _context.ExamSchedules.AnyAsync(schedule =>
            (schedule.RoomId ?? schedule.ExamShift.ExamRoomId) == roomId &&
            schedule.ExamShiftId != excludedShiftId &&
            schedule.Status != ExamScheduleStatus.Cancelled &&
            schedule.ExamShift.StartsAt < endsAt &&
            startsAt < schedule.ExamShift.EndsAt, cancellationToken);
    }

    public void ClearTracking()
    {
        // Opening reloads mutable selection state under the scheduling lock after checking immutable assets.
        _context.ChangeTracker.Clear();
    }

    public void AddShift(ExamShift shift)
    {
        _context.Add(shift);
    }

    public void AddSchedule(ExamSchedule schedule)
    {
        _context.Add(schedule);
    }

    public void AddPaperSelection(ExamShiftPaperSelection selection)
    {
        _context.Add(selection);
    }

    public void TouchShift(ExamShift shift)
    {
        if (!_context.Database.IsRelational())
        {
            shift.Revision++;
        }

        _context.Entry(shift).Property(entity => entity.Name).IsModified = true;
    }
}
