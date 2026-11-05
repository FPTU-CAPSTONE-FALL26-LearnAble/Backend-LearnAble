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
[Route("api/v{version:apiVersion}/examschedules/{scheduleId:guid}/grading-candidates")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamGradingCandidatesController : ControllerBase
{
    private readonly IExamResultService _service;
    public ExamGradingCandidatesController(IExamResultService service) => _service = service;
    [HttpGet]
    public async Task<IActionResult> Get(Guid scheduleId, [FromQuery] ExamResultQueryRequestModel query, [FromQuery] string? search, CancellationToken ct)
    {
        var actor = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var data = await _service.GetCandidatesAsync(scheduleId, actor, search, query.Page, query.PageSize, ct);
        return Ok(ApiResponse<PagedResponseModel<ExamGraderCandidateResponseModel>>.Ok(data.ToResponseModel()));
    }
}
