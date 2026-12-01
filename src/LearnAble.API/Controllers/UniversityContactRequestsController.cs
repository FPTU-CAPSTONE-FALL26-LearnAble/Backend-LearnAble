using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace LearnAble.BE.API.Controllers;
[ApiController, ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/university-contact-requests")]
public sealed class UniversityContactRequestsController(IUniversityContactService service) : ControllerBase
{
    /// <summary>Submit contact information for the LearnAble administrator.</summary>
    [AllowAnonymous, HttpPost, EnableRateLimiting("university-contact")]
    [RequestSizeLimit(32768)]
    public async Task<ActionResult<ApiResponse<UniversityContactReceiptResponseModel>>> Create(CreateUniversityContactRequestModel request, CancellationToken ct)
    {
        var result = await service.CreateAsync(request.ToServiceDto(), ct);
        // There is no public read endpoint: return a receipt without a protected Location URL.
        return StatusCode(StatusCodes.Status201Created, ApiResponse<UniversityContactReceiptResponseModel>.Ok(result.ToResponseModel(), "Contact request received."));
    }
}
