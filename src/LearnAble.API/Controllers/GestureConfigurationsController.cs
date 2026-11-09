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

[ApiController]
[ApiVersion("1.0")]
[Authorize]
[Route("api/v{version:apiVersion}/gesture-configurations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class GestureConfigurationsController : ControllerBase
{
    private readonly IGestureConfigurationService _service;
    public GestureConfigurationsController(IGestureConfigurationService service) => _service = service;

    [HttpGet("current")]
    public async Task<ActionResult<ApiResponse<GestureConfigurationResponseModel>>> Current(CancellationToken ct)
    {
        var result = await _service.GetCurrentAsync(ct);
        Response.Headers.ETag = GestureETagHelper.Create(result.SettingId, result.Version);
        return Ok(ApiResponse<GestureConfigurationResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPut("current")]
    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    public async Task<ActionResult<ApiResponse<GestureConfigurationResponseModel>>> Update(GestureConfigurationRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _service.UpdateAsync(request.ToServiceDto(), GestureETagHelper.Parse(ifMatch), ct);
        Response.Headers.ETag = GestureETagHelper.Create(result.SettingId, result.Version);
        return Ok(ApiResponse<GestureConfigurationResponseModel>.Ok(result.ToResponseModel(), "Gesture configuration saved"));
    }

    [HttpGet("catalog")]
    public async Task<ActionResult<ApiResponse<GestureCatalogResponseModel>>> Catalog(CancellationToken ct) =>
        Ok(ApiResponse<GestureCatalogResponseModel>.Ok((await _service.GetCatalogAsync(ct)).ToResponseModel()));

    [HttpGet("edit-status")]
    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    public async Task<ActionResult<ApiResponse<GestureEditStatusResponseModel>>> EditStatus(CancellationToken ct) =>
        Ok(ApiResponse<GestureEditStatusResponseModel>.Ok((await _service.GetEditStatusAsync(ct)).ToResponseModel()));

    [HttpGet]
    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<GestureVersionResponseModel>>>> History(
        [FromQuery] GestureHistoryQueryRequestModel query, CancellationToken ct)
    {
        var result = await _service.GetHistoryAsync(query.Page, query.PageSize, ct);
        return Ok(ApiResponse<PagedResponseModel<GestureVersionResponseModel>>.Ok(result.ToSchedulingResponse(item => item.ToResponseModel())));
    }

    [HttpGet("{configurationVersion:long}")]
    public async Task<ActionResult<ApiResponse<GestureConfigurationResponseModel>>> Version(long configurationVersion, CancellationToken ct)
    {
        var result = await _service.GetVersionAsync(configurationVersion, ct);
        Response.Headers.ETag = GestureETagHelper.Create(result.SettingId, result.Version);
        return Ok(ApiResponse<GestureConfigurationResponseModel>.Ok(result.ToResponseModel()));
    }
}
