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

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer/invigilation-periods")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LecturerInvigilationAvailabilityController : ControllerBase
{
    private readonly IInvigilationAvailabilityService _service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public LecturerInvigilationAvailabilityController(IInvigilationAvailabilityService service) => _service = service;
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] InvigilationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<InvigilationPeriodResponseModel>>.Ok((await _service.GetPeriodsAsync(ActorId, true, query.ToServiceDto(), ct)).ToResponseModel()));
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<InvigilationPeriodDetailResponseModel>.Ok((await _service.GetPeriodAsync(ActorId, id, true, ct)).ToResponseModel()));
    [HttpGet("{id:guid}/availability")]
    public async Task<IActionResult> Own(Guid id, CancellationToken ct)
    {
        var result = await _service.GetOwnAsync(ActorId, id, ct);
        Response.Headers.ETag = InvigilationETagHelper.Create(id, result.Revision);
        return Ok(ApiResponse<LecturerAvailabilityResponseModel>.Ok(result.ToResponseModel()));
    }
    [HttpPut("{id:guid}/availability")]
    public async Task<IActionResult> Save(Guid id, LecturerAvailabilityRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    {
        var result = await _service.SetOwnAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), request.SlotIds, ct);
        Response.Headers.ETag = InvigilationETagHelper.Create(id, result.Revision);
        return Ok(ApiResponse<LecturerAvailabilityResponseModel>.Ok(result.ToResponseModel(), "Availability saved"));
    }
}
