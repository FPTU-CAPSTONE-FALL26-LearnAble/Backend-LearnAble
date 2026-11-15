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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Student,Lecturer,Examiner")]
[Route("api/v{version:apiVersion}/exam-attempts/{attemptId:guid}")]
public sealed class ExamActivitiesController : ControllerBase
{
    private readonly IExamActivityService _service;

    public ExamActivitiesController(IExamActivityService service)
    {
        _service = service;
    }

    [Authorize(Roles = "Student")]
    [HttpPost("activity-sessions")]
    public async Task<ActionResult<ApiResponse<ActivitySessionResponseModel>>> Session(
        Guid attemptId, CreateActivitySessionRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.CreateSessionAsync(attemptId, request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<ActivitySessionResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Student")]
    [HttpPost("activities/batch")]
    [RequestSizeLimit(256 * 1024)]
    public async Task<ActionResult<ApiResponse<ActivityBatchResponseModel>>> Append(
        Guid attemptId, ActivityBatchRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.AppendAsync(attemptId, request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<ActivityBatchResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer,Examiner")]
    [HttpGet("activities")]
    public async Task<ActionResult<ApiResponse<ActivityPageResponseModel>>> List(
        Guid attemptId, [FromQuery] ActivityQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.ListAsync(attemptId, query.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<ActivityPageResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer,Examiner")]
    [HttpGet("activities/summary")]
    public async Task<ActionResult<ApiResponse<ActivitySummaryResponseModel>>> Summary(
        Guid attemptId, [FromQuery] DateTimeOffset? asOfReceivedAt, CancellationToken cancellationToken)
    {
        var result = await _service.SummaryAsync(attemptId, asOfReceivedAt, cancellationToken);
        return Ok(ApiResponse<ActivitySummaryResponseModel>.Ok(result.ToResponseModel()));
    }
}
