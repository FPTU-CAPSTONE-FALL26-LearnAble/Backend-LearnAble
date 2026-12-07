using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/exampapers/{id:guid}/scenario-audio")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamPaperScenarioAudioController(IExamPaperScenarioService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<ExamScenarioAudioResponseModel>.Ok((await service.GetAudioAsync(id, false, ct)).ToResponseModel()));
    [HttpPost("retry")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken ct,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ScenarioAudioRetryRequest? request = null) =>
        Accepted(ApiResponse<ExamScenarioAudioResponseModel>.Ok((await service.GetAudioAsync(id, true, ct,
            request is null ? null : new ScenarioAudioRetryDto(request.Language, request.VoiceId))).ToResponseModel()));
}
