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
[Authorize(Roles = "Student,Lecturer,Examiner")]
[Route("api/v{version:apiVersion}/proctoring-recordings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProctoringRecordingsController : ControllerBase
{
    private readonly IProctoringRecordingService _service;

    public ProctoringRecordingsController(IProctoringRecordingService service)
    {
        _service = service;
    }

    [HttpGet("{recordingId:guid}")]
    public async Task<ActionResult<ApiResponse<ProctoringRecordingResponseModel>>> Get(
        Guid recordingId, [FromQuery] ProctoringPageRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.GetAsync(recordingId, query.Page, query.PageSize, cancellationToken);
        return Ok(ApiResponse<ProctoringRecordingResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Student")]
    [HttpPost("{recordingId:guid}/segments/upload-url")]
    public async Task<ActionResult<ApiResponse<ProctoringUploadResponseModel>>> RegisterSegment(
        Guid recordingId, RegisterProctoringSegmentRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.RegisterSegmentAsync(recordingId, request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<ProctoringUploadResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Student")]
    [HttpPost("{recordingId:guid}/segments/{sequenceNumber:int}/complete")]
    public async Task<ActionResult<ApiResponse<ProctoringSegmentResponseModel>>> CompleteSegment(
        Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        var result = await _service.CompleteSegmentAsync(recordingId, sequenceNumber, cancellationToken);
        return Ok(ApiResponse<ProctoringSegmentResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Student")]
    [HttpPost("{recordingId:guid}/complete")]
    [ProducesResponseType(typeof(ApiResponse<ProctoringRecordingResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<ProctoringRecordingResponseModel>), StatusCodes.Status202Accepted)]
    public async Task<ActionResult<ApiResponse<ProctoringRecordingResponseModel>>> Complete(
        Guid recordingId, CompleteProctoringRecordingRequestModel request, CancellationToken cancellationToken)
    {
        var result = (await _service.CompleteAsync(recordingId, request.LastSequenceNumber!.Value, cancellationToken)).ToResponseModel();
        var response = ApiResponse<ProctoringRecordingResponseModel>.Ok(result);
        return result.Status == "Finalizing" ? StatusCode(StatusCodes.Status202Accepted, response) : Ok(response);
    }

    [Authorize(Roles = "Lecturer,Examiner")]
    [HttpGet("{recordingId:guid}/segments/{sequenceNumber:int}/playback")]
    public async Task<ActionResult<ApiResponse<ProctoringPlaybackResponseModel>>> Playback(
        Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        var result = await _service.PlaybackAsync(recordingId, sequenceNumber, cancellationToken);
        return Ok(ApiResponse<ProctoringPlaybackResponseModel>.Ok(result.ToResponseModel()));
    }

    [Authorize(Roles = "Student")]
    [HttpPut("{recordingId:guid}/segments/{sequenceNumber:int}/content")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    public async Task<IActionResult> UploadLocal(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        await _service.UploadLocalAsync(recordingId, sequenceNumber, Request.Body, cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = "Lecturer,Examiner")]
    [HttpGet("{recordingId:guid}/segments/{sequenceNumber:int}/content")]
    public async Task<IActionResult> ReadLocal(Guid recordingId, int sequenceNumber, CancellationToken cancellationToken)
    {
        var result = await _service.ReadLocalAsync(recordingId, sequenceNumber, cancellationToken);
        return File(result.Content, result.ContentType, enableRangeProcessing: true);
    }
}
