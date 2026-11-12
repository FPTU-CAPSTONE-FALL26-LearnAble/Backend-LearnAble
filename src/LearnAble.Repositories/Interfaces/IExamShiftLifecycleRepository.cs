using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamShiftLifecycleRepository
{
    Task<ExamShift?> GetAsync(Guid id, CancellationToken ct);
    Task<List<ExamSchedule>> RoomsAsync(Guid id, CancellationToken ct);
    Task<List<ExamShiftPaperSelection>> SelectionsAsync(Guid id, CancellationToken ct);
    Task<List<ExamPaperVersion>> CandidatesAsync(Guid examSubjectId, CancellationToken ct);
    Task<bool> RoomConflictAsync(Guid roomId, DateTimeOffset start, DateTimeOffset end, Guid? exceptShift, CancellationToken ct);
    void Add(ExamShift shift);
    void Add(ExamSchedule schedule);
    void Add(ExamShiftPaperSelection selection);
    void Touch(ExamShift shift);
    void ResetTracking();
}
