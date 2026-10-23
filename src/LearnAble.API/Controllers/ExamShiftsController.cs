using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.API.Models.ResponseModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Examiner,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/examshifts")]
public sealed class ExamShiftsController : ControllerBase
{
    private readonly IExamSchedulingService _service;
    public ExamShiftsController(IExamSchedulingService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamShiftResponseModel>>>> GetShiftsAsync([FromQuery] ExamSchedulingQueryRequestModel query, CancellationToken ct)
    {
        var result = await _service.GetShiftsAsync(query.ToServiceDto(), ct);
        var response = result.ToSchedulingResponse(x => x.ToResponseModel());
        return Ok(ApiResponse<PagedResponseModel<ExamShiftResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamShiftResponseModel>>> GetShiftAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.GetShiftAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamShiftResponseModel>.Ok(response, "Request processed successfully"));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExamShiftResponseModel>>> CreateShiftAsync([FromBody] ExamShiftRequestModel request, CancellationToken ct)
    {
        var result = await _service.CreateShiftAsync(request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ExamShiftResponseModel>.Ok(response, "Shift created successfully"));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamShiftResponseModel>>> UpdateShiftAsync(Guid id, [FromBody] ExamShiftRequestModel request, CancellationToken ct)
    {
        var result = await _service.UpdateShiftAsync(id, request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamShiftResponseModel>.Ok(response, "Shift updated successfully"));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> DeleteShiftAsync(Guid id, CancellationToken ct)
    {
        await _service.DeleteShiftAsync(id, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Shift deleted successfully"));
    }

    [HttpPatch("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<ExamShiftResponseModel>>> CancelShiftAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.CancelShiftAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamShiftResponseModel>.Ok(response, "Shift cancelled successfully"));
    }
}
