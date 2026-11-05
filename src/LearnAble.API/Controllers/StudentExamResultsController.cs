using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/exam-schedules/{scheduleId:guid}/result")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentExamResultsController : ControllerBase
{
    private readonly IExamResultService _service;
    public StudentExamResultsController(IExamResultService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Get(Guid scheduleId, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var dto = await _service.GetStudentResultAsync(scheduleId, studentId, ct);
        return Ok(ApiResponse<StudentExamResultResponseModel>.Ok(dto.ToResponseModel()));
    }
}
