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
[Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LecturerExamGradingController : ControllerBase
{
    private readonly IExamResultService _service;
    public LecturerExamGradingController(IExamResultService service) => _service = service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("grading-assignments")]
    public async Task<IActionResult> Assignments([FromQuery] ExamResultQueryRequestModel query, CancellationToken ct)
    {
        var dto = await _service.GetAssignmentsAsync(null, ActorId, true, query.Page, query.PageSize, ct);
        return Ok(ApiResponse<PagedResponseModel<AssignedGradingAttemptResponseModel>>.Ok(dto.ToResponseModel()));
    }

    [HttpGet("exam-attempts/{attemptId:guid}/grading")]
    public async Task<IActionResult> Get(Guid attemptId, CancellationToken ct)
    {
        var dto = await _service.GetDetailAsync(attemptId, ActorId, true, ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, dto.Revision);
        return Ok(ApiResponse<ExamGradingDetailResponseModel>.Ok(dto.ToResponseModel()));
    }

    [HttpPut("exam-attempts/{attemptId:guid}/grading/questions/{questionId:guid}")]
    public async Task<IActionResult> Grade(Guid attemptId, Guid questionId, GradeEssayRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var dto = await _service.GradeEssayAsync(attemptId, questionId, ActorId, ExamResultETagHelper.Parse(ifMatch, attemptId), request.ToServiceDto(), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, dto.Revision);
        return Ok(ApiResponse<ExamGradingDetailResponseModel>.Ok(dto.ToResponseModel(), "Essay score saved"));
    }
    [HttpPut("exam-attempts/{attemptId:guid}/grading/completion")]
    public async Task<IActionResult> Complete(Guid attemptId, MarkingCompletionRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _service.CompleteMarkingAsync(attemptId, ActorId, ExamResultETagHelper.Parse(ifMatch, attemptId), request.ToServiceDto(), ct);
        Response.Headers.ETag = ExamResultETagHelper.Create(attemptId, result.Revision);
        return Ok(ApiResponse<ExamGradingDetailResponseModel>.Ok(result.ToResponseModel(), request.Completed == true ? "Marking completion confirmed" : "Marking completion undone"));
    }

}
