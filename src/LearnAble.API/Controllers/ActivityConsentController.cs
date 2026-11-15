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
[Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/exam-schedules/{scheduleId:guid}")]
public sealed class ActivityConsentController : ControllerBase
{
    private readonly IExamActivityService _service;

    public ActivityConsentController(IExamActivityService service)
    {
        _service = service;
    }

    [HttpGet("activity-policy")]
    public async Task<ActionResult<ApiResponse<ActivityPolicyResponseModel>>> Policy(Guid scheduleId, CancellationToken cancellationToken)
    {
        var result = await _service.GetPolicyAsync(scheduleId, cancellationToken);
        return Ok(ApiResponse<ActivityPolicyResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("activity-consent")]
    public async Task<ActionResult<ApiResponse<ActivityConsentResponseModel>>> Consent(
        Guid scheduleId, ActivityConsentRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.ConsentAsync(scheduleId, request.PolicyVersion, request.Accepted, cancellationToken);
        return Ok(ApiResponse<ActivityConsentResponseModel>.Ok(result.ToResponseModel()));
    }
}
