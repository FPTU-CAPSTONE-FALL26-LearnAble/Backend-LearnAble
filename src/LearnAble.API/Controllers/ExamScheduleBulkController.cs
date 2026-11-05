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
[Route("api/v{version:apiVersion}/examschedules/bulk")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamScheduleBulkController : ControllerBase
{
    private readonly IExamScheduleBulkService _service;

    public ExamScheduleBulkController(IExamScheduleBulkService service)
    {
        _service = service;
    }

    [HttpPost("preview")]
    public async Task<ActionResult<ApiResponse<BulkExamSchedulePlanResponseModel>>> Preview(BulkExamScheduleRequestModel request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var plan = await _service.PreviewAsync(request.ToServiceDto(), actorId, ct);
        return Ok(ApiResponse<BulkExamSchedulePlanResponseModel>.Ok(plan.ToResponseModel(), plan.IsValid ? "Allocation preview ready" : "Allocation needs attention"));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BulkExamScheduleCreatedResponseModel>>> Create(CreateBulkExamScheduleRequestModel request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await _service.CreateAsync(request.ToServiceDto(), request.ExpectedPlanHash, actorId, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<BulkExamScheduleCreatedResponseModel>.Ok(result.ToResponseModel(), "Draft exam schedules created"));
    }
}
