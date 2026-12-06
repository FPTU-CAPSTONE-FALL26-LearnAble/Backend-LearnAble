using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamResultRepository
{
    Task<List<ExamGradingAssignmentTarget>> GetAssignmentTargetsAsync(Guid scheduleId, CancellationToken ct);
    Task<Page<ExamGraderCandidate>> GetCandidatesAsync(string? search, int page, int size, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginWriteAsync(Guid scheduleId, CancellationToken ct);
    Task<int> GetPendingIntegrityCountAsync(Guid scheduleId, CancellationToken ct);
    Task<ExamSchedule?> GetScheduleAsync(Guid scheduleId, CancellationToken ct);
    Task<bool> HasUnclosedShiftSchedulesAsync(Guid shiftId, CancellationToken ct);
    Task<ExamAttempt?> GetAttemptAsync(Guid attemptId, CancellationToken ct);
    Task<AppUser?> GetUserAsync(Guid userId, CancellationToken ct);
    Task<bool> HasLecturerProfileAsync(Guid lecturerId, CancellationToken ct);
    Task<List<Guid>> GetExpiredAttemptIdsAsync(Guid scheduleId, DateTimeOffset now, CancellationToken ct);
    Task<List<GradingAttemptData>> GetSubmittedAsync(Guid scheduleId, CancellationToken ct);
    Task<GradingAttemptData?> GetDetailAsync(Guid attemptId, CancellationToken ct);
    Task<ExamResult?> GetResultAsync(Guid attemptId, CancellationToken ct);
    Task<ExamGradingAssignment?> GetAssignmentAsync(Guid attemptId, CancellationToken ct);
    Task<Page<GradingAssignmentOverview>> GetAssignmentsAsync(Guid? scheduleId, Guid? lecturerId, int page, int size, CancellationToken ct);
    Task<Page<ExamGradebookRow>> GetGradebookAsync(Guid scheduleId, int page, int size, CancellationToken ct);
    Task<ExamResultReadiness> GetReadinessAsync(Guid scheduleId, CancellationToken ct);
    Task<StudentExamSheet?> GetAttendanceAsync(Guid enrollmentId, CancellationToken ct);
    Task<ExamAttempt?> GetStudentAttemptAsync(Guid enrollmentId, CancellationToken ct);
    Task<ExamEnrollment?> GetOwnEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken ct);
    Task<int> GetUnconfirmedMarkingCountAsync(Guid scheduleId, CancellationToken ct);
    Task<int> GetUnreviewedCountAsync(Guid scheduleId, CancellationToken ct);
    void AddResult(ExamResult result);
    void AddAssignment(ExamGradingAssignment assignment);
    void TouchSchedule(ExamSchedule schedule);
    void AddAudit(AuditLog audit);
    Task SaveAsync(CancellationToken ct);
}
