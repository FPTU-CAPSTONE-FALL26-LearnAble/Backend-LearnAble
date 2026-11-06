using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamResultService
{
    Task<ExamGradingDetailDto> CompleteMarkingAsync(Guid attemptId, Guid actorId, Guid expectedRevision, MarkingCompletionRequest request, CancellationToken ct);
    Task<BulkGradingAssignmentDto> AssignScheduleAsync(Guid scheduleId, Guid actorId, Guid expectedRevision, BulkAssignExamGraderRequest request, CancellationToken ct);
    Task<PagedResult<ExamGraderCandidateDto>> GetCandidatesAsync(Guid scheduleId, Guid actorId, string? search, int page, int size, CancellationToken ct);
    Task<ExamGradingDetailDto> ReviewAsync(Guid attemptId, Guid actorId, Guid expectedRevision, ReviewExamResultRequest request, CancellationToken ct);
    Task<ExamResultReleaseDto> ReleaseAsync(Guid scheduleId, Guid actorId, Guid expectedRevision, CancellationToken ct);
    Task<StudentExamResultDto> GetStudentResultAsync(Guid scheduleId, Guid studentId, CancellationToken ct);
    Task<ExamGradebookDto> GetGradebookAsync(Guid scheduleId, Guid actorId, int page, int size, CancellationToken ct);
    Task<AutoGradingResultDto> AutoGradeAsync(Guid scheduleId, Guid actorId, Guid expectedRevision, CancellationToken ct);
    Task<ExamGradingDetailDto> GetDetailAsync(Guid attemptId, Guid actorId, bool lecturer, CancellationToken ct);
    Task<GradingAssignmentDto> GetAssignmentAsync(Guid attemptId, Guid actorId, CancellationToken ct);
    Task<GradingAssignmentDto> AssignAsync(Guid attemptId, Guid actorId, Guid expectedRevision, AssignExamGraderRequest request, CancellationToken ct);
    Task<PagedResult<AssignedGradingAttemptDto>> GetAssignmentsAsync(Guid? scheduleId, Guid actorId, bool lecturer, int page, int size, CancellationToken ct);
    Task<ExamGradingDetailDto> GradeEssayAsync(Guid attemptId, Guid questionId, Guid actorId, Guid expectedRevision, GradeEssayRequest request, CancellationToken ct);
}
