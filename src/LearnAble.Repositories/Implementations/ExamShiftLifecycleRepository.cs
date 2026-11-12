using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;
public sealed class ExamShiftLifecycleRepository(LearnAbleDbContext db) : IExamShiftLifecycleRepository
{
    public Task<ExamShift?> GetAsync(Guid id, CancellationToken ct) => db.ExamShifts.Include(s => s.ExamRoom).Include(s => s.SharedExamSubject).ThenInclude(e => e!.Subject).SingleOrDefaultAsync(s => s.ExamShiftId == id, ct);
    public Task<List<ExamSchedule>> RoomsAsync(Guid id, CancellationToken ct) => db.ExamSchedules.Include(s => s.Room).Include(s => s.ExamShift).ThenInclude(s => s.ExamRoom)
        .Include(s => s.ExamSubject).ThenInclude(e => e.Subject).Where(s => s.ExamShiftId == id).OrderBy(s => s.ExamScheduleId).ToListAsync(ct);
    public Task<List<ExamShiftPaperSelection>> SelectionsAsync(Guid id, CancellationToken ct) => db.Set<ExamShiftPaperSelection>().Include(s => s.PaperVersion).Where(s => s.ExamShiftId == id).ToListAsync(ct);
    public async Task<List<ExamPaperVersion>> CandidatesAsync(Guid examSubjectId, CancellationToken ct)
    {
        var target = await db.ExamSubjects.Include(e => e.Subject).AsNoTracking().SingleOrDefaultAsync(e => e.ExamSubjectId == examSubjectId, ct);
        if (target is null) return [];
        var total = await db.Set<ExamPaperVersion>().Where(v => v.ExamPaper.ExamSubjectId == examSubjectId).Select(v => (decimal?)v.TotalScore).FirstOrDefaultAsync(ct);
        return await db.Set<ExamPaperVersion>().Include(v => v.ExamPaper).ThenInclude(p => p.ExamSubject)
            .Where(v => v.UniversityId == target.Subject.UniversityId && v.Status == PaperVersionStatus.Available && v.PublishedToPoolAt != null && v.TotalScore == total &&
                v.ExamPaper.ExamSubject.SubjectId == target.SubjectId && v.ExamPaper.ExamSubject.ExamTypeId == target.ExamTypeId &&
                v.ExamPaper.ExamSubject.SemesterId == target.SemesterId && v.ExamPaper.ExamSubject.DurationMinutes == target.DurationMinutes &&
                v.ExamPaper.ExamSubject.PassScore == target.PassScore && v.ExamPaper.ExamSubject.ScoringPolicy == target.ScoringPolicy &&
                v.ExamPaper.ExamSubject.ShuffleQuestions == target.ShuffleQuestions && v.ExamPaper.ExamSubject.ShuffleOptions == target.ShuffleOptions &&
                v.ExamPaper.ExamSubject.CameraRequired == target.CameraRequired && v.ExamPaper.ExamSubject.CameraUnavailablePolicy == target.CameraUnavailablePolicy &&
                !db.Set<ExamShiftPaperSelection>().Any(s => s.PaperVersionId == v.PaperVersionId && (s.ReleasedAt == null || s.ConsumedAt != null)))
            .OrderBy(v => v.PaperVersionId).ToListAsync(ct);
    }
    public Task<bool> RoomConflictAsync(Guid roomId, DateTimeOffset start, DateTimeOffset end, Guid? exceptShift, CancellationToken ct) => db.ExamSchedules
        .AnyAsync(s => (s.RoomId ?? s.ExamShift.ExamRoomId) == roomId && s.ExamShiftId != exceptShift && s.Status != ExamScheduleStatus.Cancelled && s.ExamShift.StartsAt < end && start < s.ExamShift.EndsAt, ct);
    public void ResetTracking() => db.ChangeTracker.Clear();
    public void Add(ExamShift shift) => db.Add(shift);
    public void Add(ExamSchedule schedule) => db.Add(schedule);
    public void Add(ExamShiftPaperSelection selection) => db.Add(selection);
    public void Touch(ExamShift shift)
    {
        if (!db.Database.IsRelational()) shift.Revision++;
        db.Entry(shift).Property(s => s.Name).IsModified = true;
    }
}
