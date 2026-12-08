using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/desktop-releases")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DesktopReleasesController(IDesktopReleaseService service) : ControllerBase
{
    [HttpGet("latest")]
    public async Task<IActionResult> Latest([FromQuery] string platform = "Windows", CancellationToken ct = default)
    {
        var release = await service.LatestAsync(platform, ct);
        return release is null ? NotFound(ApiResponse<DesktopReleaseDto>.Fail("No published release."))
            : Ok(ApiResponse<DesktopReleaseDto>.Ok(release));
    }

    [HttpGet("check")]
    public async Task<IActionResult> Check([FromQuery] string version, [FromQuery] string platform = "Windows", CancellationToken ct = default) =>
        Ok(ApiResponse<DesktopVersionCheckDto>.Ok(await service.CheckAsync(platform, version, ct)));

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<DesktopDownloadDto>.Ok(await service.DownloadAsync(id, ct)));
}

[ApiController, ApiVersion("1.0")]
[Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
[Route("api/v{version:apiVersion}/admin/desktop-releases")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminDesktopReleasesController(IDesktopReleaseService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<DesktopReleaseDto>>.Ok(await service.ListAsync(ct)));

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(537919488)]
    public async Task<IActionResult> Upload([FromForm] DesktopReleaseUploadRequest request, CancellationToken ct)
    {
        if (request.File is null) return BadRequest(ApiResponse<DesktopReleaseDto>.Fail("Installer file is required."));
        await using var stream = request.File.OpenReadStream();
        var actor = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await service.UploadAsync(request.Platform, request.Version, request.File.FileName,
            request.ReleaseNotes ?? "", request.IsRequired, stream, request.File.Length, actor, ct);
        return StatusCode(201, ApiResponse<DesktopReleaseDto>.Ok(result));
    }

    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<DesktopReleaseDto>.Ok(await service.PublishAsync(id, ct)));
}

public sealed class DesktopReleaseUploadRequest
{
    public string Platform { get; set; } = "Windows";
    public string Version { get; set; } = "";
    public string? ReleaseNotes { get; set; }
    public bool IsRequired { get; set; }
    public IFormFile? File { get; set; }
}
