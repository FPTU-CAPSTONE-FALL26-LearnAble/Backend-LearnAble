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
[Route("api/v{version:apiVersion}/examrooms")]
public sealed class ExamRoomsController : ControllerBase
{
    private readonly IExamSchedulingService _service;
    public ExamRoomsController(IExamSchedulingService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamRoomResponseModel>>>> GetRoomsAsync([FromQuery] ExamSchedulingQueryRequestModel query, CancellationToken ct)
    {
        var result = await _service.GetRoomsAsync(query.ToServiceDto(), ct);
        var response = result.ToSchedulingResponse(x => x.ToResponseModel());
        return Ok(ApiResponse<PagedResponseModel<ExamRoomResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamRoomResponseModel>>> GetRoomAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.GetRoomAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamRoomResponseModel>.Ok(response, "Request processed successfully"));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExamRoomResponseModel>>> CreateRoomAsync([FromBody] ExamRoomRequestModel request, CancellationToken ct)
    {
        var result = await _service.CreateRoomAsync(request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ExamRoomResponseModel>.Ok(response, "Room created successfully"));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamRoomResponseModel>>> UpdateRoomAsync(Guid id, [FromBody] ExamRoomRequestModel request, CancellationToken ct)
    {
        var result = await _service.UpdateRoomAsync(id, request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamRoomResponseModel>.Ok(response, "Room updated successfully"));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> DeleteRoomAsync(Guid id, CancellationToken ct)
    {
        await _service.DeleteRoomAsync(id, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Room deleted successfully"));
    }
}
