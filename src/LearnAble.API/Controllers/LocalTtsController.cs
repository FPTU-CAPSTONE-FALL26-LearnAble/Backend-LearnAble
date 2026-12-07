using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers;

/// <summary>Lecturer-owned PDF page/PPTX slide narration, immutable generation jobs and explicit audio publication.</summary>
[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer")]
[EnableRateLimiting("local-tts"), RequestSizeLimit(1024 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LocalTtsController(ILocalTtsService service) : ControllerBase
{
    [HttpGet("tts-options")]
    public ActionResult<ApiResponse<TtsOptionsDto>> Options() => Ok(ApiResponse<TtsOptionsDto>.Ok(service.Options()));

    [HttpGet("materials/{materialId:guid}/slides")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TtsPageDto>>>> Pages(Guid materialId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<TtsPageDto>>.Ok(await service.PagesAsync(materialId, ct)));

    [HttpPatch("slides/{slideId:guid}/tts-text")]
    public async Task<IActionResult> Edit(Guid slideId, TtsTextRequest request, CancellationToken ct)
    {
        await service.EditAsync(slideId, request.Text, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [HttpPost("slides/{slideId:guid}/audio/generate")]
    [HttpPost("slides/{slideId:guid}/audio/regenerate")]
    [ProducesResponseType(typeof(ApiResponse<TtsJobDto>), 202)]
    public async Task<IActionResult> Generate(Guid slideId, TtsGenerateRequest request, CancellationToken ct) =>
        StatusCode(202, ApiResponse<TtsJobDto>.Ok(await service.GenerateAsync(slideId, new(request.Text, request.VoiceId, request.Speed, request.IdempotencyKey), ct)));

    [HttpPost("materials/{materialId:guid}/audio/generate")]
    [ProducesResponseType(typeof(ApiResponse<TtsBatchDto>), 202)]
    public async Task<IActionResult> GenerateAll(Guid materialId, TtsBatchRequest request, CancellationToken ct) =>
        StatusCode(202, ApiResponse<TtsBatchDto>.Ok(await service.GenerateAllAsync(materialId, request.IdempotencyKey, request.SlideIds, request.VoiceId, request.Speed, ct)));

    [HttpGet("tts-jobs/{jobId:guid}")]
    public async Task<ActionResult<ApiResponse<TtsJobDto>>> Job(Guid jobId, CancellationToken ct) => Ok(ApiResponse<TtsJobDto>.Ok(await service.JobAsync(jobId, ct)));

    [HttpPost("tts-jobs/{jobId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid jobId, CancellationToken ct)
    {
        await service.CancelAsync(jobId, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [HttpGet("tts-batches/{batchId:guid}")]
    public async Task<ActionResult<ApiResponse<TtsBatchDto>>> Batch(Guid batchId, CancellationToken ct) =>
        Ok(ApiResponse<TtsBatchDto>.Ok(await service.BatchAsync(batchId, ct)));

    [HttpGet("slides/{slideId:guid}/audio/versions")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TtsAudioDto>>>> Versions(Guid slideId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<TtsAudioDto>>.Ok(await service.VersionsAsync(slideId, ct)));

    [HttpPost("slides/{slideId:guid}/audio/{audioId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid slideId, Guid audioId, CancellationToken ct)
    {
        await service.ApproveAsync(slideId, audioId, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [HttpGet("slides/{slideId:guid}/audio/{audioId:guid}/playback-url")]
    public async Task<ActionResult<ApiResponse<TtsLinkDto>>> Preview(Guid slideId, Guid audioId, CancellationToken ct) =>
        Ok(ApiResponse<TtsLinkDto>.Ok(await service.PreviewAsync(slideId, audioId, ct)));

    [HttpGet("tts-agents")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TtsDeviceDto>>>> Devices(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<TtsDeviceDto>>.Ok(await service.DevicesAsync(ct)));

    [HttpDelete("tts-agents/{agentId:guid}")]
    public async Task<IActionResult> Revoke(Guid agentId, CancellationToken ct)
    {
        await service.RevokeAsync(agentId, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }
}
