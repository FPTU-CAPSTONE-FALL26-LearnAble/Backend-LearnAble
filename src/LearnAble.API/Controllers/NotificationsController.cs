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
[Authorize(Roles = "Admin,Staff,Examiner")]
[Route("api/v{version:apiVersion}/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public NotificationsController(INotificationService service) => _service = service;
    private void Tag(Guid id, Guid revision) => Response.Headers.ETag = NotificationETagHelper.Create(id, revision);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] NotificationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<NotificationResponseModel>>.Ok((await _service.GetManagedAsync(ActorId, query.ToServiceDto(), ct)).ToResponseModel()));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await _service.GetManagedAsync(ActorId, id, ct);
        Tag(id, result.Revision);
        return Ok(ApiResponse<NotificationResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost]
    public async Task<IActionResult> Create(NotificationWriteRequestModel request, CancellationToken ct)
    {
        var result = await _service.CreateAsync(ActorId, request.ToServiceDto(), ct);
        Tag(result.NotificationId, result.Revision);
        return StatusCode(201, ApiResponse<NotificationResponseModel>.Ok(result.ToResponseModel(), "Notification draft created"));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, NotificationWriteRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _service.UpdateAsync(ActorId, id, NotificationETagHelper.Parse(ifMatch, id), request.ToServiceDto(), ct);
        Tag(id, result.Revision);
        return Ok(ApiResponse<NotificationResponseModel>.Ok(result.ToResponseModel(), "Notification draft updated"));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        await _service.DeleteAsync(ActorId, id, NotificationETagHelper.Parse(ifMatch, id), ct);
        return Ok(ApiResponse<object?>.Ok(null, "Notification draft deleted"));
    }

    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _service.PublishAsync(ActorId, id, NotificationETagHelper.Parse(ifMatch, id), ct);
        Tag(id, result.Notification.Revision);
        return Ok(ApiResponse<NotificationPublishedResponseModel>.Ok(result.ToResponseModel(), "Notification published"));
    }

    [HttpPatch("{id:guid}/archive")]
    public async Task<IActionResult> Archive(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _service.ArchiveAsync(ActorId, id, NotificationETagHelper.Parse(ifMatch, id), ct);
        Tag(id, result.Revision);
        return Ok(ApiResponse<NotificationResponseModel>.Ok(result.ToResponseModel(), "Notification archived"));
    }

    [HttpGet("recipient-candidates")]
    public async Task<IActionResult> Candidates([FromQuery] NotificationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<NotificationRecipientResponseModel>>.Ok((await _service.GetCandidatesAsync(ActorId, query.ToServiceDto(), ct)).ToResponseModel()));

    [HttpGet("{id:guid}/recipients/preview")]
    public async Task<IActionResult> Preview(Guid id, [FromQuery] NotificationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<NotificationRecipientResponseModel>>.Ok((await _service.PreviewRecipientsAsync(ActorId, id, query.ToServiceDto(), ct)).ToResponseModel()));

    [HttpGet("{id:guid}/recipients")]
    public async Task<IActionResult> Recipients(Guid id, [FromQuery] NotificationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<NotificationRecipientResponseModel>>.Ok((await _service.GetRecipientsAsync(ActorId, id, query.ToServiceDto(), ct)).ToResponseModel()));
}
