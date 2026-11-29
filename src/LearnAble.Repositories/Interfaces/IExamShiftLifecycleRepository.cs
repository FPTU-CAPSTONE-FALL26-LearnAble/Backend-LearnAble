using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamShiftLifecycleRepository
{
    Task<ExamShift?> GetShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<List<ExamSchedule>> GetSchedulesAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> HasImageAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<ExamShiftImage?> GetImageAsync(Guid shiftId, CancellationToken cancellationToken);
    void AddImage(ExamShiftImage image);
    void RemoveImage(ExamShiftImage image);
    Task<List<ExamAttempt>> GetActiveAttemptsAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<List<ExamShiftPaperSelection>> GetPaperSelectionsAsync(Guid id, CancellationToken cancellationToken);
    Task<decimal?> GetReferenceTotalScoreAsync(Guid examSubjectId, CancellationToken cancellationToken);
    Task<List<ExamPaperVersion>> GetAvailablePaperVersionsAsync(CompatibleExamPaperFilter filter, CancellationToken cancellationToken);
    Task<bool> HasRoomConflictAsync(
        Guid roomId,
        DateTimeOffset start,
        DateTimeOffset end,
        Guid? exceptShift,
        CancellationToken cancellationToken
    );
    void AddShift(ExamShift shift);
    void AddSchedule(ExamSchedule schedule);
    void AddPaperSelection(ExamShiftPaperSelection selection);
    void TouchShift(ExamShift shift);
    void ClearTracking();
}
