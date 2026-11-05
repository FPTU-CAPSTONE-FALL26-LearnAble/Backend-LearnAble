using System.Security.Claims;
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
[ApiVersion("1.0")]
[Authorize(Roles = "Examiner")]
[Route("api/v{version:apiVersion}/examschedules/{scheduleId:guid}/grading-assignments")]
public sealed class ExamScheduleGradingAssignmentsController : ControllerBase
{
    private readonly IExamResultService _service;
    public ExamScheduleGradingAssignmentsController(IExamResultService service) => _service = service;
    [HttpGet]
    public async Task<IActionResult> Get(Guid scheduleId, [FromQuery] ExamResultQueryRequestModel query, CancellationToken ct)
    {
        var actor = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var dto = await _service.GetAssignmentsAsync(scheduleId, actor, false, query.Page, query.PageSize, ct);
        return Ok(ApiResponse<PagedResponseModel<GradingAssignmentResponseModel>>.Ok(dto.ToResponseModel()));
    }
}
