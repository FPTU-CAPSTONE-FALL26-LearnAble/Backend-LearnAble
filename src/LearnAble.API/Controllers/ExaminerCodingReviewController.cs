using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Services.Coding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0")]
[Authorize(Roles = "Examiner")]
[Route("api/v{version:apiVersion}/exam-attempts/{attemptId:guid}/coding-review")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExaminerCodingReviewController(CodingReviewService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Review(Guid attemptId, CancellationToken ct) =>
        Ok(ApiResponse<CodingReviewDto>.Ok(await service.ReviewAsync(attemptId, ct)));

    [HttpGet("questions/{questionId:guid}/submissions")]
    public async Task<IActionResult> History(Guid attemptId, Guid questionId, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(ApiResponse<LearnAble.BE.Services.DTOs.PagedResult<CodingSubmissionSummaryDto>>.Ok(
            await service.HistoryAsync(attemptId, questionId, page, pageSize, ct)));

    [HttpGet("questions/{questionId:guid}/submissions/{submissionId:guid}")]
    public async Task<IActionResult> Submission(Guid attemptId, Guid questionId, Guid submissionId, CancellationToken ct) =>
        Ok(ApiResponse<CodingSubmissionDetailDto>.Ok(await service.SubmissionAsync(attemptId, questionId, submissionId, ct)));
}
