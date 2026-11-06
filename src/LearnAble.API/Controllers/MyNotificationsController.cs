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
[Authorize]
[Route("api/v{version:apiVersion}/me/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyNotificationsController : ControllerBase
{
    private readonly INotificationService _service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public MyNotificationsController(INotificationService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] NotificationQueryRequestModel query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResponseModel<InboxNotificationResponseModel>>.Ok((await _service.GetInboxAsync(ActorId, query.ToServiceDto(), ct)).ToResponseModel()));

    [HttpGet("unread-count")]
    public async Task<IActionResult> Count(CancellationToken ct) =>
        Ok(ApiResponse<NotificationUnreadResponseModel>.Ok(new(await _service.UnreadCountAsync(ActorId, ct))));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<InboxNotificationResponseModel>.Ok((await _service.GetInboxAsync(ActorId, id, ct)).ToResponseModel()));

    [HttpPatch("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<NotificationReadResponseModel>.Ok(new(await _service.ReadAsync(ActorId, id, ct)), "Notification marked read"));

    [HttpPatch("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken ct) =>
        Ok(ApiResponse<NotificationReadResponseModel>.Ok(new(await _service.ReadAsync(ActorId, null, ct)), "Notifications marked read"));
}
