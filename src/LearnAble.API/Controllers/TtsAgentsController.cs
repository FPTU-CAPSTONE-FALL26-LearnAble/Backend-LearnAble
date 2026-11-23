using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Authentication;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}")]
[EnableRateLimiting("local-tts"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TtsAgentsController(ILocalTtsService service) : ControllerBase
{
    private Guid AgentId => Guid.Parse(User.FindFirstValue("tts_agent_id")!);

    [Authorize(Roles = "Lecturer"), HttpPost("tts-agents/register")]
    public async Task<ActionResult<ApiResponse<TtsPairDto>>> Register(TtsRegisterRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TtsPairDto>.Ok(await service.RegisterAsync(request.DeviceName, request.AgentVersion, request.ModelVersion, request.Capabilities, ct)));

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpPost("tts-agents/heartbeat")]
    public async Task<IActionResult> Heartbeat(TtsHeartbeatRequest request, CancellationToken ct)
    {
        await service.DeviceHeartbeatAsync(AgentId, request.ModelVersion, request.Capabilities, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpPost("tts-agents/jobs/claim")]
    public async Task<ActionResult<ApiResponse<TtsClaimDto?>>> Claim(CancellationToken ct) => Ok(ApiResponse<TtsClaimDto?>.Ok(await service.ClaimAsync(AgentId, ct)));

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpPost("tts-jobs/{jobId:guid}/heartbeat")]
    public async Task<IActionResult> Renew(Guid jobId, TtsLeaseRequest request, CancellationToken ct)
    {
        var lease = await service.RenewAsync(AgentId, jobId, request.LeaseToken, ct);
        return Ok(ApiResponse<TtsLeaseDto>.Ok(lease));
    }

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpDelete("tts-agents/current")]
    public async Task<IActionResult> Unpair(CancellationToken ct)
    {
        await service.RevokeAsync(AgentId, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpPost("tts-jobs/{jobId:guid}/upload-url")]
    public async Task<ActionResult<ApiResponse<TtsLinkDto>>> Upload(Guid jobId, TtsLeaseRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TtsLinkDto>.Ok(await service.UploadAsync(AgentId, jobId, request.LeaseToken, ct)));

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpPost("tts-jobs/{jobId:guid}/complete")]
    public async Task<IActionResult> Complete(Guid jobId, TtsLeaseRequest request, CancellationToken ct)
    {
        await service.CompleteAsync(AgentId, jobId, request.LeaseToken, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [Authorize(AuthenticationSchemes = TtsAgentAuthenticationHandler.SchemeName), HttpPost("tts-jobs/{jobId:guid}/fail")]
    public async Task<IActionResult> Fail(Guid jobId, TtsFailRequest request, CancellationToken ct)
    {
        await service.FailAsync(AgentId, jobId, request.LeaseToken, request.Retryable, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }
}
