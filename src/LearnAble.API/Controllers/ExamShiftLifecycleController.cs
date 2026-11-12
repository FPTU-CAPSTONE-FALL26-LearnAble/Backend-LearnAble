using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[ApiController, ApiVersion("1.0"), Authorize(Roles = "Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/exam-shifts")]
public sealed class ExamShiftLifecycleController : ControllerBase
{
    private readonly IExamShiftLifecycleService _examShiftLifecycleService;
    public ExamShiftLifecycleController(IExamShiftLifecycleService examShiftLifecycleService)
    {
        _examShiftLifecycleService = examShiftLifecycleService;
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Create(SharedExamShiftRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.CreateAsync(request.ToServiceDto(), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpPost("preview")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SharedShiftRoomPreviewResponseModel>>>> Preview(SharedExamShiftRequestModel request, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.PreviewAsync(request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SharedShiftRoomPreviewResponseModel>>.Ok(result.Select(r => r.ToResponseModel()).ToList()));
    }

    [HttpPut("{shiftId:guid}")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Update(
        Guid shiftId,
        SharedExamShiftRequestModel request,
        [FromHeader(Name = "If-Match")] string? revision,
        CancellationToken cancellationToken
    )
    {
        var result = await _examShiftLifecycleService.UpdateAsync(shiftId, request.ToServiceDto(), ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpGet("{shiftId:guid}")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Get(Guid shiftId, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.GetAsync(shiftId, cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpGet("{shiftId:guid}/paper-selection")]
    public async Task<ActionResult<ApiResponse<ShiftPaperSelectionResponseModel?>>> GetSelection(Guid shiftId, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.SelectionAsync(shiftId, cancellationToken);
        return Ok(ApiResponse<ShiftPaperSelectionResponseModel?>.Ok(result?.ToResponseModel()));
    }

    [HttpPost("{shiftId:guid}/paper-selection")]
    public async Task<ActionResult<ApiResponse<ShiftPaperSelectionResponseModel>>> Reserve(
        Guid shiftId,
        ShiftPaperSelectionRequestModel request,
        [FromHeader(Name = "If-Match")] string? revision,
        CancellationToken cancellationToken
    )
    {
        var result = await _examShiftLifecycleService.ReserveAsync(shiftId, request.OperationId, ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken);
        return Ok(ApiResponse<ShiftPaperSelectionResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("{shiftId:guid}/paper-selection/release")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Release(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.ReleaseAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpPost("{shiftId:guid}/publish")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Publish(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.PublishAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpPost("{shiftId:guid}/open")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Open(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.OpenAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpPost("{shiftId:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Cancel(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken cancellationToken)
    {
        var result = await _examShiftLifecycleService.CancelAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    private ActionResult<ApiResponse<SharedExamShiftResponseModel>> Respond(SharedExamShiftResponseModel s)
    {
        Response.Headers.ETag = s.ETag;
        return Ok(ApiResponse<SharedExamShiftResponseModel>.Ok(s));
    }
}
