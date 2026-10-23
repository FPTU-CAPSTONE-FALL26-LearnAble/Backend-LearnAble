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
[Route("api/v{version:apiVersion}/examrooms/{roomId:guid}/seats")]
public sealed class RoomSeatsController : ControllerBase
{
    private readonly IExamSchedulingService _service;
    public RoomSeatsController(IExamSchedulingService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<RoomSeatResponseModel>>>> GetSeatsAsync(Guid roomId, CancellationToken ct)
    {
        var result = await _service.GetSeatsAsync(roomId, ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<RoomSeatResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<RoomSeatResponseModel>>> CreateSeatAsync(Guid roomId, [FromBody] RoomSeatRequestModel request, CancellationToken ct)
    {
        var result = await _service.CreateSeatAsync(roomId, request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RoomSeatResponseModel>.Ok(response, "Seat created successfully"));
    }

    [HttpPut("{seatId:guid}")]
    public async Task<ActionResult<ApiResponse<RoomSeatResponseModel>>> UpdateSeatAsync(Guid roomId, Guid seatId, [FromBody] RoomSeatRequestModel request, CancellationToken ct)
    {
        var result = await _service.UpdateSeatAsync(roomId, seatId, request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<RoomSeatResponseModel>.Ok(response, "Seat updated successfully"));
    }

    [HttpDelete("{seatId:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> DeleteSeatAsync(Guid roomId, Guid seatId, CancellationToken ct)
    {
        await _service.DeleteSeatAsync(roomId, seatId, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Seat deleted successfully"));
    }
}
