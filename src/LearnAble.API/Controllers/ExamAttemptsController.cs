using System.Security.Claims;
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
[ApiVersion("1.0")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/exam-attempts")]
[StableErrorCodes]
public sealed class ExamAttemptsController : ControllerBase
{
    public const long MaxRequestBytes = 1_048_576;
    private readonly IExamAttemptService _service;
    public ExamAttemptsController(IExamAttemptService service)
    {
        _service = service;
    }

    private Guid StudentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("{attemptId:guid}")]
    public async Task<ActionResult<ApiResponse<ExamAttemptSessionResponseModel>>> Get(Guid attemptId, CancellationToken cancellationToken)
    {
        var result = await _service.GetAsync(attemptId, StudentId, cancellationToken);
        return Ok(ApiResponse<ExamAttemptSessionResponseModel>.Ok(result.ToResponseModel(), "Attempt retrieved"));
    }

    [HttpPut("{attemptId:guid}/answers/{attemptQuestionId:guid}")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ApiResponse<SaveAnswerResponseModel>>> SaveAnswer(Guid attemptId, Guid attemptQuestionId, [FromBody] SaveAnswerRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.SaveAnswerAsync(attemptId, StudentId, request.ToServiceDto(attemptQuestionId), cancellationToken);
        return Ok(ApiResponse<SaveAnswerResponseModel>.Ok(result.ToResponseModel(), "Answer saved"));
    }

    [HttpPost("{attemptId:guid}/submit")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ApiResponse<SubmitAttemptResponseModel>>> Submit(Guid attemptId, [FromBody] SubmitAttemptRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.SubmitAsync(attemptId, StudentId, request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<SubmitAttemptResponseModel>.Ok(result.ToResponseModel(), "Attempt submitted"));
    }

    [HttpPost("{attemptId:guid}/operations/status")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ApiResponse<OperationStatusListResponseModel>>> GetOperationStatuses(Guid attemptId, [FromBody] OperationStatusRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.GetOperationStatusesAsync(attemptId, StudentId, request.OperationIds!, cancellationToken);
        return Ok(ApiResponse<OperationStatusListResponseModel>.Ok(result.ToResponseModel(), "Operation status retrieved"));
    }
}
