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
[Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/exam-schedules/{scheduleId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RecordingConsentController : ControllerBase
{
    private readonly IProctoringRecordingService _service;

    public RecordingConsentController(IProctoringRecordingService service)
    {
        _service = service;
    }

    [HttpGet("recording-policy")]
    public async Task<ActionResult<ApiResponse<ProctoringPolicyResponseModel>>> Policy(Guid scheduleId, CancellationToken cancellationToken)
    {
        var result = await _service.GetPolicyAsync(scheduleId, cancellationToken);
        return Ok(ApiResponse<ProctoringPolicyResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("recording-consent")]
    public async Task<ActionResult<ApiResponse<ProctoringConsentResponseModel>>> Consent(
        Guid scheduleId, ProctoringConsentRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.ConsentAsync(scheduleId, request.PolicyVersion, request.Accepted, cancellationToken);
        return Ok(ApiResponse<ProctoringConsentResponseModel>.Ok(result.ToResponseModel()));
    }
}
