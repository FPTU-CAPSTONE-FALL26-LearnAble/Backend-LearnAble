using LearnAble.BE.Services.Audio;
using Microsoft.AspNetCore.Authorization;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[Authorize]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class QuestionOptionsController : ControllerBase
{
    private readonly IQuestionOptionService _questionOptionService;

    public QuestionOptionsController(IQuestionOptionService questionOptionService)
    {
        _questionOptionService = questionOptionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] QuestionOptionQueryRequestModel query)
    {
        var result = await _questionOptionService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<QuestionOptionResponseModel>>.Ok(mapped));
        }

        var requestedFields = query.Fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var shapedItems = mapped.Items
            .Select(item => FieldSelector.Select(item, requestedFields))
            .ToList();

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
    public async Task<ActionResult<ApiResponse<QuestionOptionResponseModel>>> GetById(Guid id)
    {
        var option = await _questionOptionService.GetByIdAsync(id);
        if (option is null)
            return NotFound(ApiResponse<QuestionOptionResponseModel>.Fail("Question option not found"));

        return Ok(ApiResponse<QuestionOptionResponseModel>.Ok(option.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<QuestionOptionResponseModel>>> Create([FromBody] CreateQuestionOptionRequestModel request)
    {
        try
        {
            var created = await _questionOptionService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<QuestionOptionResponseModel>.Ok(created.ToResponseModel(), "Question option created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.OptionId }, response);
        }
        catch (QuestionNotFoundException ex)
        {
            return NotFound(ApiResponse<QuestionOptionResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateDisplayOrderException ex)
        {
            return Conflict(ApiResponse<QuestionOptionResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateQuestionOptionRequestModel request)
    {
        try
        {
            var updated = await _questionOptionService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Question option not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Question option updated successfully"));
        }
        catch (DuplicateDisplayOrderException ex)
        {
            return Conflict(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id)
    {
        var deleted = await _questionOptionService.DeleteAsync(id);
        if (!deleted)
            return NotFound(ApiResponse<object?>.Fail("Question option not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Question option deleted successfully"));
    }

    /// <summary>Upload or replace the current MP3 audio (maximum 10 MB).</summary>
    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPut("{id:guid}/audio")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<AudioFileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<AudioFileDto>), StatusCodes.Status201Created)]
    [RequestSizeLimit(Mp3Upload.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = Mp3Upload.MaxRequestBytes)]
    public async Task<IActionResult> UploadAudio(Guid id, [FromForm] AudioUploadRequest request,
        [FromServices] IQuestionAudioService audioService, CancellationToken ct)
    {
        if (request.File.Length == 0 || request.File.Length > Mp3Upload.MaxBytes)
            return BadRequest(ApiResponse<object?>.Fail("Provide a nonempty MP3 file of at most 10 MB."));
        using var stream = request.File.OpenReadStream();
        var result = await audioService.UploadOptionAsync(id, request.File.FileName, stream, ct);
        var response = ApiResponse<AudioFileDto>.Ok(result.Audio, "Audio uploaded successfully");
        if (result.Created)
            return CreatedAtAction(nameof(GetAudio), new { id, version = RouteData.Values["version"] }, response);
        return Ok(response);
    }

    /// <summary>Get a private audio playback URL valid for ten minutes.</summary>
    [HttpGet("{id:guid}/audio")]
    [ProducesResponseType(typeof(ApiResponse<AudioPlaybackDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAudio(Guid id, [FromServices] IQuestionAudioService audioService, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var audio = await audioService.GetOptionAsync(id, ct);
        return Ok(ApiResponse<AudioPlaybackDto>.Ok(audio));
    }

    /// <summary>Delete audio from S3 and PostgreSQL while retaining its parent. Repeated deletes return 200 with a response message.</summary>
    [Authorize(Roles = "Lecturer,Admin")]
    [HttpDelete("{id:guid}/audio")]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAudio(Guid id, [FromServices] IQuestionAudioService audioService, CancellationToken ct)
    {
        await audioService.RemoveOptionAudioAsync(id, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Audio deleted successfully"));
    }
}
