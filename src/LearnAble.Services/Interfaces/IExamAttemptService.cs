using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamAttemptService
{
    Task<ExamAttemptStartResult> StartAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken);
    Task<ExamAttemptSessionDto> GetByScheduleAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken);
    Task<ExamAttemptSessionDto> GetAsync(Guid attemptId, Guid studentId, CancellationToken cancellationToken);
    Task<SaveAnswerResultDto> SaveAnswerAsync(Guid attemptId, Guid studentId, AnswerOperationDto operation, CancellationToken cancellationToken);
    Task<SubmitAttemptResultDto> SubmitAsync(Guid attemptId, Guid studentId, SubmitAttemptRequest request, CancellationToken cancellationToken);
    Task<OperationStatusResultDto> GetOperationStatusesAsync(Guid attemptId, Guid studentId, IReadOnlyCollection<Guid> operationIds, CancellationToken cancellationToken);
}
