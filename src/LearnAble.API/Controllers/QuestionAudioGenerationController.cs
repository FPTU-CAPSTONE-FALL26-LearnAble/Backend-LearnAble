using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

/// <summary>
/// Progress of background text-to-speech generation for question and answer audio. Students never call this:
/// they receive short-lived playback URLs for frozen exam audio through the exam attempt endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Lecturer,Examiner")]
[Route("api/v{version:apiVersion}/question-audio-generation")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QuestionAudioGenerationController : ControllerBase
{
    private readonly IQuestionAudioGenerationService _service;

    public QuestionAudioGenerationController(IQuestionAudioGenerationService service)
    {
        _service = service;
    }

    /// <summary>Counts of Ready/Pending/Processing/Failed/Missing segments for a subject's question bank, with the Failed segments.</summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<AudioGenerationSummaryResponseModel>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<AudioGenerationSummaryResponseModel>>> GetSummary(
        [FromQuery] AudioGenerationSummaryRequestModel request, CancellationToken cancellationToken)
    {
        var summary = await _service.GetSummaryAsync(request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<AudioGenerationSummaryResponseModel>.Ok(summary.ToResponseModel()));
    }

    /// <summary>Audio state of a question and each of its answer options.</summary>
    [HttpGet("questions/{questionId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<QuestionAudioGenerationResponseModel>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<QuestionAudioGenerationResponseModel>>> GetQuestion(Guid questionId, CancellationToken cancellationToken)
    {
        var question = await _service.GetQuestionAsync(questionId, cancellationToken);
        return Ok(ApiResponse<QuestionAudioGenerationResponseModel>.Ok(question.ToResponseModel()));
    }

    /// <summary>Queues Failed segments again (and, by default, segments that have no audio) for a subject or one question.</summary>
    [Authorize(Roles = "Lecturer")]
    [HttpPost("retry")]
    [ProducesResponseType(typeof(ApiResponse<AudioGenerationRetryResponseModel>), StatusCodes.Status202Accepted)]
    public async Task<ActionResult<ApiResponse<AudioGenerationRetryResponseModel>>> Retry(
        [FromBody] RetryAudioGenerationRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.RetryAsync(request.ToServiceDto(), cancellationToken);
        return StatusCode(StatusCodes.Status202Accepted,
            ApiResponse<AudioGenerationRetryResponseModel>.Ok(result.ToResponseModel(), "Audio generation queued"));
    }
}
