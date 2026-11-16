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
[StableErrorCodes]
[Authorize(Roles = "Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/integrity-reviews")]
public sealed class IntegrityReviewsController(IIntegrityReviewBrowser browser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<IntegrityReviewSummaryResponseModel>>>> List(
        [FromQuery] IntegrityReviewSearchRequestModel query, CancellationToken token)
    {
        var page = await browser.ListAsync(query.ToServiceDto(), token);
        return Ok(ApiResponse<PagedResponseModel<IntegrityReviewSummaryResponseModel>>.Ok(page.ToSchedulingResponse(row => row.ToResponseModel())));
    }
}
