using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamScheduleBulkService
{
    Task<BulkExamSchedulePlanDto> PreviewAsync(BulkExamScheduleRequest request, Guid actorId, CancellationToken ct);
    Task<BulkExamScheduleCreatedDto> CreateAsync(BulkExamScheduleRequest request, string expectedPlanHash, Guid actorId, CancellationToken ct);
}
