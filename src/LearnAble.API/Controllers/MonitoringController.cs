using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/monitoring")]
[Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MonitoringController(IMonitoringService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<MonitoringResponseModel>>> Get(CancellationToken cancellationToken)
    {
        var snapshot = await service.GetSnapshotAsync(cancellationToken);
        return Ok(ApiResponse<MonitoringResponseModel>.Ok(snapshot.ToResponseModel()));
    }
}
