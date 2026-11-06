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
public sealed class ExamAttemptTimeExtensionsController : ControllerBase
{
    private readonly IExamTimeExtensionService _service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public ExamAttemptTimeExtensionsController(IExamTimeExtensionService service) => _service = service;

    [HttpGet("time-extension")]
    public async Task<IActionResult> Get(Guid attemptId, CancellationToken ct)
    {
        var result = await _service.GetAsync(attemptId, ActorId, ct);
        Response.Headers.ETag = ExamTimeExtensionETagHelper.Create(attemptId, result.Revision);
        return Ok(ApiResponse<ExamTimeExtensionStateResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("time-extensions")]
    public async Task<IActionResult> Extend(Guid attemptId, ExtendExamTimeRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _service.ExtendAsync(attemptId, ActorId, ExamTimeExtensionETagHelper.Parse(ifMatch, attemptId), request.ToServiceDto(), ct);
        Response.Headers.ETag = ExamTimeExtensionETagHelper.Create(attemptId, result.Current.Revision);
        return Ok(ApiResponse<ExamTimeExtensionResultResponseModel>.Ok(result.ToResponseModel(), "Exam time extension processed"));
    }
}
