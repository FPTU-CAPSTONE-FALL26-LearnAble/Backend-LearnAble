using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;
[ApiController, ApiVersion("1.0")]
[Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
[Route("api/v{version:apiVersion}/admin/university-contact-requests")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminUniversityContactRequestsController(IUniversityContactService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] UniversityContactQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<UniversityContactResponseModel>>.Ok((await service.ListAsync(query.Search, query.Status, query.PageNumber, query.PageSize, ct)).ToResponseModel()));
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await service.GetAsync(id, ct);
        Response.Headers.ETag = UniversityContactETagHelper.Create(id, result.Revision);
        return Ok(ApiResponse<UniversityContactResponseModel>.Ok(result.ToResponseModel()));
    }
    [HttpPatch("{id:guid}")]
    [RequestSizeLimit(32768)]
    public async Task<IActionResult> Update(Guid id, UpdateUniversityContactRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await service.UpdateAsync(id, UniversityContactETagHelper.Parse(ifMatch, id), request.ToServiceDto(), ct);
        Response.Headers.ETag = UniversityContactETagHelper.Create(id, result.Revision);
        return Ok(ApiResponse<UniversityContactResponseModel>.Ok(result.ToResponseModel()));
    }
}
