using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamIntegrityService
{
    Task<ExamIntegrityReviewDto> GetAsync(Guid attemptId, int page, int pageSize, CancellationToken cancellationToken);
    Task<PagedResult<ExamIntegrityListItemDto>> ListAsync(Guid scheduleId, string? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<ExamIntegrityReviewDto> ReportAsync(Guid attemptId, ReportExamIntegrityRequest request, CancellationToken cancellationToken);
    Task<ExamIntegrityReviewDto> ResolveAsync(Guid attemptId, Guid expectedRevision, ResolveExamIntegrityRequest request, CancellationToken cancellationToken);
}
