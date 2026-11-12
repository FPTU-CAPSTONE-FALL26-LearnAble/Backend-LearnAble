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
[Route("api/v{version:apiVersion}/me/shortcuts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyShortcutsController : ControllerBase
{
    private readonly IUserShortcutService _service;

    public MyShortcutsController(IUserShortcutService service)
    {
        _service = service;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("catalog")]
    public async Task<ActionResult<ApiResponse<UserShortcutCatalogResponseModel>>> GetCatalog(CancellationToken cancellationToken)
    {
        var result = await _service.GetCatalogAsync(UserId, cancellationToken);
        return Ok(ApiResponse<UserShortcutCatalogResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<UserShortcutResponseModel>>>> List(CancellationToken cancellationToken)
    {
        var result = await _service.GetMineAsync(UserId, cancellationToken);
        var response = result.Select(shortcut => shortcut.ToResponseModel()).ToList();
        return Ok(ApiResponse<IReadOnlyList<UserShortcutResponseModel>>.Ok(response));
    }

    [HttpGet("{shortcutId:guid}")]
    public async Task<ActionResult<ApiResponse<UserShortcutResponseModel>>> Get(Guid shortcutId, CancellationToken cancellationToken)
    {
        var result = await _service.GetMineAsync(UserId, shortcutId, cancellationToken);
        Response.Headers.ETag = UserShortcutETagHelper.Create(result.ShortcutId, result.Revision);
        return Ok(ApiResponse<UserShortcutResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserShortcutResponseModel>>> Create(
        [FromBody] UserShortcutRequestModel request,
        CancellationToken cancellationToken)
    {
        var result = await _service.CreateAsync(UserId, request.ToServiceDto(), cancellationToken);
        Response.Headers.ETag = UserShortcutETagHelper.Create(result.ShortcutId, result.Revision);
        var response = ApiResponse<UserShortcutResponseModel>.Ok(result.ToResponseModel(), "Shortcut created successfully");
        return CreatedAtAction(nameof(Get), new { shortcutId = result.ShortcutId, version = "1" }, response);
    }

    [HttpPut("{shortcutId:guid}")]
    public async Task<ActionResult<ApiResponse<UserShortcutResponseModel>>> Update(
        Guid shortcutId,
        [FromBody] UserShortcutRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        var revision = UserShortcutETagHelper.Parse(ifMatch, shortcutId);
        var result = await _service.UpdateAsync(UserId, shortcutId, revision, request.ToServiceDto(), cancellationToken);
        Response.Headers.ETag = UserShortcutETagHelper.Create(result.ShortcutId, result.Revision);
        return Ok(ApiResponse<UserShortcutResponseModel>.Ok(result.ToResponseModel(), "Shortcut updated successfully"));
    }

    [HttpDelete("{shortcutId:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(
        Guid shortcutId,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        var revision = UserShortcutETagHelper.Parse(ifMatch, shortcutId);
        await _service.DeleteAsync(UserId, shortcutId, revision, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Shortcut deleted successfully"));
    }
}
