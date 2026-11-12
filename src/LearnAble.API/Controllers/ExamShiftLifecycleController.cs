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
public sealed class ExamShiftLifecycleController(IExamShiftLifecycleService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Create(SharedExamShiftRequestModel request, CancellationToken ct)
        => Respond((await service.CreateAsync(request.ToServiceDto(), ct)).ToResponseModel());
    [HttpPost("preview")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SharedShiftRoomPreviewResponseModel>>>> Preview(SharedExamShiftRequestModel request, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<SharedShiftRoomPreviewResponseModel>>.Ok((await service.PreviewAsync(request.ToServiceDto(), ct)).Select(r => r.ToResponseModel()).ToList()));
    [HttpPut("{shiftId:guid}")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Update(Guid shiftId, SharedExamShiftRequestModel request, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.UpdateAsync(shiftId, request.ToServiceDto(), ETagHelper.ParseIfMatch(revision, shiftId), ct)).ToResponseModel());
    [HttpGet("{shiftId:guid}")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Get(Guid shiftId, CancellationToken ct)
        => Respond((await service.GetAsync(shiftId, ct)).ToResponseModel());
    [HttpGet("{shiftId:guid}/paper-selection")]
    public async Task<ActionResult<ApiResponse<ShiftPaperSelectionResponseModel?>>> GetSelection(Guid shiftId, CancellationToken ct)
        => Ok(ApiResponse<ShiftPaperSelectionResponseModel?>.Ok((await service.SelectionAsync(shiftId, ct))?.ToResponseModel()));
    [HttpPost("{shiftId:guid}/paper-selection")]
    public async Task<ActionResult<ApiResponse<ShiftPaperSelectionResponseModel>>> Reserve(Guid shiftId, ShiftPaperSelectionRequestModel request, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Ok(ApiResponse<ShiftPaperSelectionResponseModel>.Ok((await service.ReserveAsync(shiftId, request.OperationId, ETagHelper.ParseIfMatch(revision, shiftId), ct)).ToResponseModel()));
    [HttpPost("{shiftId:guid}/paper-selection/release")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Release(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.ReleaseAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), ct)).ToResponseModel());
    [HttpPost("{shiftId:guid}/publish")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Publish(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.PublishAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), ct)).ToResponseModel());
    [HttpPost("{shiftId:guid}/open")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Open(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.OpenAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), ct)).ToResponseModel());
    [HttpPost("{shiftId:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<SharedExamShiftResponseModel>>> Cancel(Guid shiftId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.CancelAsync(shiftId, ETagHelper.ParseIfMatch(revision, shiftId), ct)).ToResponseModel());
    private ActionResult<ApiResponse<SharedExamShiftResponseModel>> Respond(SharedExamShiftResponseModel s)
    { Response.Headers.ETag = s.ETag; return Ok(ApiResponse<SharedExamShiftResponseModel>.Ok(s)); }
}
