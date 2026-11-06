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

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Examiner")]
[Route("api/v{version:apiVersion}/invigilation-periods")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvigilationPeriodsController : ControllerBase
{
    private readonly IInvigilationAvailabilityService _service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public InvigilationPeriodsController(IInvigilationAvailabilityService service) => _service = service;
    private IActionResult Period(InvigilationPeriodResponseModel result)
    {
        Response.Headers.ETag = InvigilationETagHelper.Create(result.PeriodId, result.Revision);
        return Ok(ApiResponse<InvigilationPeriodResponseModel>.Ok(result));
    }
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] InvigilationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<InvigilationPeriodResponseModel>>.Ok((await _service.GetPeriodsAsync(ActorId, false, query.ToServiceDto(), ct)).ToResponseModel()));
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await _service.GetPeriodAsync(ActorId, id, false, ct);
        Response.Headers.ETag = InvigilationETagHelper.Create(id, result.Period.Revision);
        return Ok(ApiResponse<InvigilationPeriodDetailResponseModel>.Ok(result.ToResponseModel()));
    }
    [HttpPost]
    public async Task<IActionResult> Create(InvigilationPeriodRequestModel request, CancellationToken ct)
    {
        var result = await _service.CreatePeriodAsync(ActorId, request.ToServiceDto(), ct);
        Response.Headers.ETag = InvigilationETagHelper.Create(result.PeriodId, result.Revision);
        return StatusCode(201, ApiResponse<InvigilationPeriodResponseModel>.Ok(result.ToResponseModel(), "Invigilation period created"));
    }
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, InvigilationPeriodRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) =>
        Period((await _service.UpdatePeriodAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), request.ToServiceDto(), ct)).ToResponseModel());
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    {
        await _service.DeletePeriodAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), ct);
        return Ok(ApiResponse<object?>.Ok(null, "Invigilation period deleted"));
    }
    [HttpPost("{id:guid}/open")]
    public async Task<IActionResult> Open(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Period((await _service.OpenPeriodAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), ct)).ToResponseModel());
    [HttpPost("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Period((await _service.ClosePeriodAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), ct)).ToResponseModel());
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Period((await _service.CancelPeriodAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), ct)).ToResponseModel());
    [HttpPost("{id:guid}/slots")]
    public async Task<IActionResult> AddSlots(Guid id, InvigilationSlotBatchRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    {
        var result = await _service.AddSlotsAsync(ActorId, id, InvigilationETagHelper.Parse(tag, id), request.Slots.Select(slot => slot.ToServiceDto()).ToList(), ct);
        return StatusCode(201, ApiResponse<List<InvigilationSlotResponseModel>>.Ok(result.Select(InvigilationAvailabilityModelMapper.ToResponseModel).ToList(), "Slots created; reload period ETag"));
    }
    [HttpGet("{id:guid}/slots/{slotId:guid}")]
    public async Task<IActionResult> GetSlot(Guid id, Guid slotId, CancellationToken ct)
    {
        var result = await _service.GetSlotAsync(ActorId, id, slotId, ct);
        Response.Headers.ETag = InvigilationETagHelper.Create(slotId, result.Revision);
        return Ok(ApiResponse<InvigilationSlotResponseModel>.Ok(result.ToResponseModel()));
    }
    [HttpPut("{id:guid}/slots/{slotId:guid}")]
    public async Task<IActionResult> UpdateSlot(Guid id, Guid slotId, InvigilationSlotRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    {
        var result = await _service.UpdateSlotAsync(ActorId, id, slotId, InvigilationETagHelper.Parse(tag, slotId), request.ToServiceDto(), ct);
        Response.Headers.ETag = InvigilationETagHelper.Create(slotId, result.Revision);
        return Ok(ApiResponse<InvigilationSlotResponseModel>.Ok(result.ToResponseModel()));
    }
    [HttpDelete("{id:guid}/slots/{slotId:guid}")]
    public async Task<IActionResult> DeleteSlot(Guid id, Guid slotId, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    {
        await _service.DeleteSlotAsync(ActorId, id, slotId, InvigilationETagHelper.Parse(tag, slotId), ct);
        return Ok(ApiResponse<object?>.Ok(null, "Slot deleted; reload period ETag"));
    }
    [HttpGet("{id:guid}/registrations")]
    public async Task<IActionResult> Registrations(Guid id, [FromQuery] InvigilationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<InvigilationRegistrationResponseModel>>.Ok((await _service.GetRegistrationsAsync(ActorId, id, query.ToServiceDto(), ct)).ToResponseModel()));
    [HttpGet("{id:guid}/slots/{slotId:guid}/candidates")]
    public async Task<IActionResult> Candidates(Guid id, Guid slotId, [FromQuery] InvigilationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<InvigilationRegistrationResponseModel>>.Ok((await _service.GetCandidatesAsync(ActorId, id, slotId, query.ToServiceDto(), ct)).ToResponseModel()));
}
