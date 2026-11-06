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
    [HttpPut]
    public async Task<ActionResult<ApiResponse<BulkGradingAssignmentResponseModel>>> Assign(Guid scheduleId,
        [FromBody] BulkAssignExamGraderRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var expectedRevision = ExamResultETagHelper.Parse(ifMatch, scheduleId);
        var result = await _service.AssignScheduleAsync(scheduleId, actorId, expectedRevision, request.ToServiceDto(), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(scheduleId, result.Revision);
        return Ok(ApiResponse<BulkGradingAssignmentResponseModel>.Ok(result.ToResponseModel(), "Grading assignments updated"));
    }

    [HttpGet]
    public async Task<IActionResult> Get(Guid scheduleId, [FromQuery] ExamResultQueryRequestModel query, CancellationToken ct)
    {
        var actor = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var dto = await _service.GetAssignmentsAsync(scheduleId, actor, false, query.Page, query.PageSize, ct);
        return Ok(ApiResponse<PagedResponseModel<AssignedGradingAttemptResponseModel>>.Ok(dto.ToResponseModel()));
    }
}
