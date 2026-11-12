using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamRoomOperationRepository
{
    Task<bool> HasUnclosedSchedulesAsync(Guid shiftId, Guid excludedScheduleId, CancellationToken cancellationToken);
    // Attempt writers must acquire this SAME transaction before checking attendance
    // and creating/resuming an attempt. Keep all writes in the scoped DbContext.
    Task<IRepositoryTransaction?> BeginOperationAsync(CancellationToken cancellationToken);
    Task<ExamSchedule?> GetScheduleAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<InvigilatorAssignment?> GetAssignmentAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken);
    Task<Page<ExamRoomStudentData>> GetStudentsAsync(Guid scheduleId, ExamRoomStudentFilter filter, CancellationToken cancellationToken);
    Task<ExamEnrollment?> GetEnrollmentAsync(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken);
    Task<ExamEnrollment?> GetOwnEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken);
    Task<StudentExamSheet?> GetSheetAsync(Guid enrollmentId, CancellationToken cancellationToken);
    Task<ExamPaper?> GetPaperAsync(Guid paperId, CancellationToken cancellationToken);
    Task<List<RoomSeat>> GetRoomSeatsAsync(Guid roomId, CancellationToken cancellationToken);
    Task<List<StudentExamSheet>> GetActiveSheetsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<bool> HasActiveAttemptsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<ExamAttendanceEvent?> GetAttendanceEventAsync(Guid enrollmentId, Guid operationId, CancellationToken cancellationToken);
    Task<bool> HasAttemptAsync(Guid enrollmentId, CancellationToken cancellationToken);
    void AddAttendanceEvent(ExamAttendanceEvent attendanceEvent);
    void TouchAttendance(StudentExamSheet sheet);
    void AddAudit(AuditLog audit);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
