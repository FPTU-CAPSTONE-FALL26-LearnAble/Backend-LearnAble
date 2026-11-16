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
    private readonly IIntegrityReviewBrowser _service;

    public ExamScheduleIntegrityController(IIntegrityReviewBrowser service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<IntegrityReviewSummaryResponseModel>>>> List(
        Guid scheduleId, [FromQuery] IntegrityReviewSearchRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.ListAsync(query.ToServiceDto(scheduleId), cancellationToken);
        return Ok(ApiResponse<PagedResponseModel<IntegrityReviewSummaryResponseModel>>.Ok(result.ToSchedulingResponse(item => item.ToResponseModel())));
    }
}
