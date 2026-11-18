using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;
public interface IPracticeService
{
    Task<PracticeSessionDto> CreateAsync(CreatePracticeSessionRequest request, CancellationToken token);
    Task<List<PracticeSessionDto>> ListAsync(bool student, CancellationToken token);
    Task<PracticeResultsDto> ResultsAsync(Guid id, CancellationToken token);
    Task<PracticeSessionDto> SetStudentsAsync(Guid id, SetPracticeStudentsRequest request, CancellationToken token);
    Task<PracticeSessionDto> TransitionAsync(Guid id, PracticeTransitionRequest request, CancellationToken token);
    Task<PracticeSessionDto> ReleaseAsync(Guid id, PracticeReleaseRequest request, CancellationToken token);
    Task<PracticeAttemptDto> AttemptAsync(Guid id, bool start, CancellationToken token);
    Task<SaveAnswerResultDto> SaveAsync(Guid id, AnswerOperationDto request, CancellationToken token);
    Task<PracticeAttemptDto> SubmitAsync(Guid id, SubmitAttemptRequest request, CancellationToken token);
    Task<PracticeGradingDto> GradingAsync(Guid id, Guid attemptId, CancellationToken token);
    Task<PracticeGradingDto> GradeAsync(Guid id, Guid attemptId, Guid questionId, PracticeGradeRequest request, CancellationToken token);
    Task<PracticeStudentResultDto> StudentResultAsync(Guid id, CancellationToken token);
    Task<PracticeReportFile> ExportAsync(Guid id, CancellationToken token);
    Task<LearnAble.BE.Services.Coding.CodingJobDto> EnqueueCodeAsync(Guid sessionId, Guid attemptId, Guid questionId, Guid operationId, long expectedRevision, bool run, CancellationToken token);
    Task FinalizeDueAsync(CancellationToken token);
}
