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
[Authorize(Roles = "Student,Lecturer")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/me/exam-schedules")]
public sealed class MyExamSchedulesController : ControllerBase
{
    private readonly IExamSchedulingService _service;
    public MyExamSchedulesController(IExamSchedulingService service)
    {
        _service = service;
    }

    [HttpGet("{scheduleId:guid}/shift-image")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<ApiResponse<PlaybackResponseModel>>> GetShiftImage(Guid scheduleId, CancellationToken ct)
    {
        var image = await _service.GetMyShiftImageAsync(scheduleId, ct);
        return Ok(ApiResponse<PlaybackResponseModel>.Ok(new(image.Url, image.ExpiresAt)));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<MyExamScheduleResponseModel>>>> Get([FromQuery] ExamSchedulingQueryRequestModel query, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = Enum.Parse<LearnAble.BE.Services.Enums.UserRole>(User.FindFirstValue(ClaimTypes.Role)!);
        var result = await _service.GetMySchedulesAsync(userId, role, query.ToServiceDto(), ct);
        return Ok(ApiResponse<PagedResponseModel<MyExamScheduleResponseModel>>.Ok(result.ToSchedulingResponse(x => x.ToResponseModel())));
    }
}
