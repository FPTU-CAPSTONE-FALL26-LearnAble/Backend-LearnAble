using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Student"), Route("api/v{version:apiVersion}/student")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentSlideAudioController(ILocalTtsService service) : ControllerBase
{
    [HttpGet("materials/{materialId:guid}/slides")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TtsStudentPageDto>>>> Pages(Guid materialId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<TtsStudentPageDto>>.Ok(await service.StudentPagesAsync(materialId, ct)));

    [HttpGet("slides/{slideId:guid}/audio/playback-url")]
    public async Task<ActionResult<ApiResponse<TtsPlaybackDto>>> Playback(Guid slideId, CancellationToken ct) =>
        Ok(ApiResponse<TtsPlaybackDto>.Ok(await service.PublishedAsync(slideId, ct)));
}
