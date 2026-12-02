using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer/questions")]
[EnableRateLimiting("local-tts"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LocalQuestionTtsController(ILocalTtsService service) : ControllerBase
{
    /// <summary>Queues question narration and, by default, its answer options for the lecturer's local TTS Agent.</summary>
    [HttpPost("{questionId:guid}/audio/generate")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TtsQuestionJobDto>>), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Generate(Guid questionId, TtsQuestionGenerateRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status202Accepted, ApiResponse<IReadOnlyList<TtsQuestionJobDto>>.Ok(
            await service.GenerateQuestionAsync(questionId, new(request.IdempotencyKey, request.IncludeOptions, request.Force, request.Language, request.VoiceId), ct),
            "Audio generation queued"));
}
