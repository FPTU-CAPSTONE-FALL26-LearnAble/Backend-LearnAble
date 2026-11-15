using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamActivityService
{
    Task<ActivityPolicyDto> GetPolicyAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<ActivityConsentDto> ConsentAsync(Guid scheduleId, string policyVersion, bool accepted, CancellationToken cancellationToken);
    Task<ActivitySessionDto> CreateSessionAsync(Guid attemptId, CreateActivitySessionRequest request, CancellationToken cancellationToken);
    Task<ActivityBatchDto> AppendAsync(Guid attemptId, ActivityBatchRequest request, CancellationToken cancellationToken);
    Task<ActivityPageDto> ListAsync(Guid attemptId, ActivityQuery query, CancellationToken cancellationToken);
    Task<ActivitySummaryDto> SummaryAsync(Guid attemptId, DateTimeOffset? asOfReceivedAt, CancellationToken cancellationToken);
}
