using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamAttendanceFinalizationRepository
{
    Task<List<Guid>> GetDueScheduleIdsAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);
    Task<IRepositoryTransaction?> BeginOperationAsync(CancellationToken cancellationToken);
    Task<ExamSchedule?> GetScheduleAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<StudentExamSheet>> GetRegisteredSheetsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<bool> HasMissingSheetsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<bool> HasAttemptAsync(Guid enrollmentId, CancellationToken cancellationToken);
    void AddAttendanceEvent(ExamAttendanceEvent attendanceEvent);
    void TouchAttendance(StudentExamSheet sheet);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
