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
[Route("api/v{version:apiVersion}/exam-attempts/{attemptId:guid}/recordings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AttemptProctoringRecordingsController : ControllerBase
{
    private readonly IProctoringRecordingService _service;

    public AttemptProctoringRecordingsController(IProctoringRecordingService service)
    {
        _service = service;
    }

    [Authorize(Roles = "Student")]
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<ProctoringRecordingResponseModel>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<ProctoringRecordingResponseModel>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ProctoringRecordingResponseModel>>> Create(
        Guid attemptId, CreateProctoringRecordingRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _service.CreateAsync(attemptId, request.ClientRecordingId, cancellationToken);
        var response = ApiResponse<ProctoringRecordingResponseModel>.Ok(result.Recording.ToResponseModel());
        return result.Created ? StatusCode(StatusCodes.Status201Created, response) : Ok(response);
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ProctoringRecordingResponseModel>>>> List(
        Guid attemptId, [FromQuery] ProctoringPageRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.ListAsync(attemptId, query.Page, query.PageSize, cancellationToken);
        return Ok(ApiResponse<PagedResponseModel<ProctoringRecordingResponseModel>>.Ok(result.ToSchedulingResponse(recording => recording.ToResponseModel())));
    }
}
