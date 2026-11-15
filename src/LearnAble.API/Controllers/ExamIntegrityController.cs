using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[StableErrorCodes]
[ApiVersion("1.0")]
[Authorize(Roles = "Lecturer,Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/exam-attempts/{attemptId:guid}/integrity")]
public sealed class ExamIntegrityController : ControllerBase
{
    private readonly IExamIntegrityService _service;

    public ExamIntegrityController(IExamIntegrityService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ExamIntegrityReviewResponseModel>>> Get(
        Guid attemptId, [FromQuery] ExamIntegrityQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.GetAsync(attemptId, query.Page, query.PageSize, cancellationToken);
        Response.Headers.ETag = ExamIntegrityETagHelper.Create(attemptId, result.Revision);
        return Ok(ApiResponse<ExamIntegrityReviewResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("reports")]
    public async Task<ActionResult<ApiResponse<ExamIntegrityReviewResponseModel>>> Report(
        Guid attemptId, ReportExamIntegrityRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.ReportAsync(attemptId, request.ToServiceDto(), cancellationToken);
        Response.Headers.ETag = ExamIntegrityETagHelper.Create(attemptId, result.Revision);
        return Ok(ApiResponse<ExamIntegrityReviewResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Examiner")]
    [HttpPost("resolve")]
    public async Task<ActionResult<ApiResponse<ExamIntegrityReviewResponseModel>>> Resolve(Guid attemptId,
        ResolveExamIntegrityRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var result = await _service.ResolveAsync(attemptId, ExamIntegrityETagHelper.Parse(ifMatch, attemptId), request.ToServiceDto(), cancellationToken);
        Response.Headers.ETag = ExamIntegrityETagHelper.Create(attemptId, result.Revision);
        return Ok(ApiResponse<ExamIntegrityReviewResponseModel>.Ok(result.ToResponseModel()));
    }
}
