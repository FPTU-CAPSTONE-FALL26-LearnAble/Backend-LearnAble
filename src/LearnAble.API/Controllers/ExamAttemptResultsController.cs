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
[Route("api/v{version:apiVersion}/exam-attempts/{attemptId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamAttemptResultsController : ControllerBase
{
    private readonly IExamResultService _service;
    public ExamAttemptResultsController(IExamResultService service) => _service = service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("grading")]
    public async Task<IActionResult> Get(Guid attemptId, CancellationToken ct)
    {
        var dto = await _service.GetDetailAsync(attemptId, ActorId, false, ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, dto.Revision);
        return Ok(ApiResponse<ExamGradingDetailResponseModel>.Ok(dto.ToResponseModel()));
    }

    [HttpGet("grading-assignment")]
    public async Task<IActionResult> Assignment(Guid attemptId, CancellationToken ct)
    {
        var dto = await _service.GetAssignmentAsync(attemptId, ActorId, ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, dto.Revision);
        return Ok(ApiResponse<GradingAssignmentResponseModel>.Ok(dto.ToResponseModel()));
    }

    [HttpPut("grading-assignment")]
    public async Task<IActionResult> Assign(Guid attemptId, AssignExamGraderRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var dto = await _service.AssignAsync(attemptId, ActorId, ExamResultETagHelper.Parse(ifMatch, attemptId), request.ToServiceDto(), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, dto.Revision);
        return Ok(ApiResponse<GradingAssignmentResponseModel>.Ok(dto.ToResponseModel(), "Essay grader assigned"));
    }

    [HttpPut("grading/review")]
    public async Task<IActionResult> Review(Guid attemptId, ReviewExamResultRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var dto = await _service.ReviewAsync(attemptId, ActorId, ExamResultETagHelper.Parse(ifMatch, attemptId), request.ToServiceDto(), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, dto.Revision);
        return Ok(ApiResponse<ExamGradingDetailResponseModel>.Ok(dto.ToResponseModel(), "Result review updated"));
    }
}
