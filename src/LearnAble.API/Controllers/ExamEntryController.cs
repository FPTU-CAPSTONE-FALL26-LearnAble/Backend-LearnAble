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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/exam-schedules")]
public sealed class ExamEntryController : ControllerBase
{
    private readonly IExamEntryService _service;
    public ExamEntryController(IExamEntryService service)
    {
        _service = service;
    }

    [HttpGet("{scheduleId:guid}/entry-status")]
    public async Task<ActionResult<ApiResponse<ExamEntryStatusResponseModel>>> GetEntryStatus(Guid scheduleId, CancellationToken cancellationToken)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await _service.GetEntryStatusAsync(scheduleId, studentId, cancellationToken);
        return Ok(ApiResponse<ExamEntryStatusResponseModel>.Ok(result.ToResponseModel()));
    }
}
