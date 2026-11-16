using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;

public interface IIntegrityReviewBrowser
{
    Task<PagedResult<IntegrityReviewSummaryDto>> ListAsync(IntegrityReviewSearch search, CancellationToken token);
}
