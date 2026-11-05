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
[Route("api/v{version:apiVersion}/examschedules/{scheduleId:guid}/results")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamScheduleResultsController : ControllerBase
{
    private readonly IExamResultService _service;
    public ExamScheduleResultsController(IExamResultService service) => _service = service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ExamGradebookResponseModel>>> Get(Guid scheduleId, [FromQuery] ExamResultQueryRequestModel query, CancellationToken ct)
    {
        var dto = await _service.GetGradebookAsync(scheduleId, ActorId, query.Page, query.PageSize, ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(scheduleId, dto.Revision);
        return Ok(ApiResponse<ExamGradebookResponseModel>.Ok(dto.ToResponseModel()));
    }

    [HttpPost("auto-grade")]
    public async Task<ActionResult<ApiResponse<AutoGradingResultResponseModel>>> Grade(Guid scheduleId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var dto = await _service.AutoGradeAsync(scheduleId, ActorId, ExamResultETagHelper.Parse(ifMatch, scheduleId), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(scheduleId, dto.Revision);
        return Ok(ApiResponse<AutoGradingResultResponseModel>.Ok(dto.ToResponseModel(), "Automatic grading completed"));
    }

    [HttpPost("release")]
    public async Task<IActionResult> Release(Guid scheduleId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var dto = await _service.ReleaseAsync(scheduleId, ActorId, ExamResultETagHelper.Parse(ifMatch, scheduleId), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(scheduleId, dto.Revision);
        return Ok(ApiResponse<ExamResultReleaseResponseModel>.Ok(dto.ToResponseModel(), "Results released"));
    }
}

