using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IPracticeSelfPacedService
{
    Task<PracticeActivityDto> CreateActivityAsync(PracticeActivityRequest request, CancellationToken ct);
    Task<PracticeActivityDto> UpdateActivityAsync(Guid id, PracticeActivityUpdate request, CancellationToken ct);
    Task<PagedResult<PracticeActivityDto>> ActivitiesAsync(bool student, PracticeActivityQuery query, CancellationToken ct);
    Task<PracticeActivityDto> ActivityAsync(Guid id, bool student, CancellationToken ct);
    Task<PracticeProgressDto> ProgressSelfPacedAsync(Guid id, CancellationToken ct);
    Task<PracticeActivityDto> PublishActivityAsync(Guid id, PracticeTransitionRequest request, bool publish, CancellationToken ct);
    Task<PracticeAttemptDto> StartSelfPacedAsync(Guid id, Guid operationId, CancellationToken ct);
    Task<PracticeAttemptDto> SelfPacedAttemptAsync(Guid id, CancellationToken ct);
    Task<PracticeAnswerSavedDto> SaveSelfPacedAsync(Guid id, AnswerOperationDto request, CancellationToken ct);
    Task<PracticeAttemptDto> SubmitSelfPacedAsync(Guid id, SubmitAttemptRequest request, CancellationToken ct);
    Task<PracticeAttemptDto> AbandonSelfPacedAsync(Guid id, PracticeAttemptEndRequest request, CancellationToken ct);
    Task<PagedResult<PracticeAttemptHistoryDto>> HistorySelfPacedAsync(Guid activityId, bool student, PracticeActivityQuery query, CancellationToken ct);
    Task<PracticeStudentResultDto> ResultSelfPacedAsync(Guid id, CancellationToken ct);
    Task<PracticeGradingDto> GradingSelfPacedAsync(Guid id, CancellationToken ct);
    Task<PracticeGradingDto> GradeSelfPacedAsync(Guid id, Guid questionId, PracticeGradeRequest request, CancellationToken ct);
}
