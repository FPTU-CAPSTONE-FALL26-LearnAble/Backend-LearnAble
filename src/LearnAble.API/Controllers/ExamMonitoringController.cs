using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[StableErrorCodes]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}")]
public sealed class ExamMonitoringController(IExamMonitoringService service) : ControllerBase
{
    [Authorize(Roles = "Student")]
    [HttpPost("exam-attempts/{attemptId:guid}/monitoring/heartbeat")]
    public async Task<ActionResult<ApiResponse<MonitoringHeartbeatResponseModel>>> Heartbeat(Guid attemptId,
        MonitoringHeartbeatRequestModel request, CancellationToken cancellationToken)
    {
        var result = await service.HeartbeatAsync(attemptId,
            new MonitoringHeartbeat(request.ClientSessionId, request.SequenceNumber, request.CameraStatus), cancellationToken);
        return Ok(ApiResponse<MonitoringHeartbeatResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer,Examiner")]
    [HttpGet("examschedules/{scheduleId:guid}/monitoring")]
    public async Task<ActionResult<ApiResponse<ExamMonitoringResponseModel>>> Get(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Ok(ApiResponse<ExamMonitoringResponseModel>.Ok((await service.GetAsync(scheduleId, cancellationToken)).ToResponseModel()));
    }
}
