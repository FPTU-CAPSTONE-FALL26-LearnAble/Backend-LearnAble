using LearnAble.BE.Services.Audio;
using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[Authorize(Roles = "Lecturer,Examiner")]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class QuestionsController : ControllerBase
{
    private readonly IQuestionService _questionService;
    public QuestionsController(IQuestionService questionService)
    {
        _questionService = questionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] QuestionQueryRequestModel query)
    {
        var result = await _questionService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();
        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<QuestionResponseModel>>.Ok(mapped));
        }

        var requestedFields = query.Fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var shapedItems = mapped.Items.Select(item => FieldSelector.Select(item, requestedFields)).ToList();
        var shapedResponse = new
        {
            items = shapedItems,
            mapped.PageNumber,
            mapped.PageSize,
            mapped.TotalCount,
            mapped.TotalPages,
            mapped.HasPreviousPage,
            mapped.HasNextPage
        };
        return Ok(ApiResponse<object>.Ok(shapedResponse));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<QuestionResponseModel>>> GetById(Guid id)
    {
        var question = await _questionService.GetByIdAsync(id);
        if (question is null)
        {
            return NotFound(ApiResponse<QuestionResponseModel>.Fail("Question not found"));
        }

        return Ok(ApiResponse<QuestionResponseModel>.Ok(question.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<QuestionResponseModel>>> Create([FromBody] CreateQuestionRequestModel request)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);
        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId) || roleClaim is null || !Enum.TryParse<UserRole>(roleClaim, out var role))
        {
            return Unauthorized(ApiResponse<QuestionResponseModel>.Fail("Invalid token"));
        }

        var created = await _questionService.CreateAsync(request.ToServiceDto(userId, role));
        var response = ApiResponse<QuestionResponseModel>.Ok(created.ToResponseModel(), "Question created successfully");
        return CreatedAtAction(nameof(GetById), new { id = created.QuestionId }, response);
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost("{id:guid}/copy")]
    public async Task<IActionResult> Copy(Guid id, CopyQuestionRequestModel request, [FromServices] IQuestionCopyService copies, CancellationToken ct)
    {
        var copy = await copies.CopyAsync(id, request.TargetPurpose!.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = copy.QuestionId }, ApiResponse<QuestionResponseModel>.Ok(copy.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateQuestionRequestModel request)
    {
        var updated = await _questionService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
        {
            return NotFound(ApiResponse<object?>.Fail("Question not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Question updated successfully"));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPatch("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object?>>> Archive(Guid id)
    {
        var archived = await _questionService.ArchiveAsync(id);
        if (!archived)
        {
            return NotFound(ApiResponse<object?>.Fail("Question not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Question archived successfully"));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id, [FromServices] IQuestionActivationService activationService, CancellationToken ct)
    {
        await activationService.ActivateQuestionAsync(id, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Question activated successfully"));
    }

    /// <summary>Upload or replace the current MP3 audio (maximum 10 MB).</summary>
    [Authorize(Roles = "Lecturer")]
    [HttpPut("{id:guid}/audio")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<AudioFileResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<AudioFileResponseModel>), StatusCodes.Status201Created)]
    [RequestSizeLimit(Mp3Upload.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = Mp3Upload.MaxRequestBytes)]
    public async Task<IActionResult> UploadAudio(
        Guid id,
        [FromForm] AudioUploadRequest request,
        [FromServices] IQuestionAudioService audioService,
        CancellationToken ct
    )
    {
        if (request.File.Length == 0 || request.File.Length > Mp3Upload.MaxBytes)
        {
            return BadRequest(ApiResponse<object?>.Fail("Provide a nonempty MP3 file of at most 10 MB."));
        }

        using var stream = request.File.OpenReadStream();
        var result = await audioService.UploadQuestionAsync(id, request.File.FileName, stream, ct);
        var response = ApiResponse<AudioFileResponseModel>.Ok(result.Audio.ToResponseModel(), "Audio uploaded successfully");
        if (result.Created)
        {
            return CreatedAtAction(nameof(GetAudio), new { id, version = RouteData.Values["version"] }, response);
        }

        return Ok(response);
    }

    /// <summary>Get a private audio playback URL valid for ten minutes.</summary>
    [HttpGet("{id:guid}/audio")]
    [ProducesResponseType(typeof(ApiResponse<AudioPlaybackResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAudio(Guid id, [FromServices] IQuestionAudioService audioService, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var audio = await audioService.GetQuestionAsync(id, ct);
        return Ok(ApiResponse<AudioPlaybackResponseModel>.Ok(audio.ToResponseModel()));
    }

    /// <summary>Delete audio from S3 and PostgreSQL while retaining its parent. Repeated deletes return 200 with a response message.</summary>
    [Authorize(Roles = "Lecturer")]
    [HttpDelete("{id:guid}/audio")]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAudio(Guid id, [FromServices] IQuestionAudioService audioService, CancellationToken ct)
    {
        await audioService.RemoveQuestionAudioAsync(id, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Audio deleted successfully"));
    }
}
