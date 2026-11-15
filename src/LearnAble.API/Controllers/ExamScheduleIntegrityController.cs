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
[StableErrorCodes]
[ApiVersion("1.0")]
[Authorize(Roles = "Lecturer,Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/examschedules/{scheduleId:guid}/integrity-reviews")]
public sealed class ExamScheduleIntegrityController : ControllerBase
{
    private readonly IExamIntegrityService _service;

    public ExamScheduleIntegrityController(IExamIntegrityService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamIntegrityListItemResponseModel>>>> List(
        Guid scheduleId, [FromQuery] ExamIntegrityQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.ListAsync(scheduleId, query.Status, query.Page, query.PageSize, cancellationToken);
        return Ok(ApiResponse<PagedResponseModel<ExamIntegrityListItemResponseModel>>.Ok(result.ToSchedulingResponse(item => item.ToResponseModel())));
    }
}
