using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[StableErrorCodes]
[Authorize(Roles = "Staff,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/account-imports")]
public sealed class AccountImportsController(IAccountImportService service) : ControllerBase
{
    private IActionResult Download(AccountImportFile file) => File(file.Content, file.ContentType, file.FileName);
    [HttpGet("template")]
    public async Task<IActionResult> Template([FromQuery] string role, [FromQuery] Guid? universityId, CancellationToken token) => Download(await service.TemplateAsync(role, token, universityId));
    [HttpPost("preview")]
    [RequestSizeLimit(LearnAble.BE.Services.Settings.UserPhotoSettings.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LearnAble.BE.Services.Settings.UserPhotoSettings.MaximumRequestBytes)]
    public async Task<ActionResult<ApiResponse<AccountImportBatchResponseModel>>> Preview([FromForm] AccountImportUploadRequestModel request, CancellationToken token)
    {
        if (!request.File.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) { return BadRequest(ApiResponse<object?>.Fail("Only .xlsx files are supported.")); }
        await using var stream = request.File.OpenReadStream();
        await using var photoStream = request.PhotosZip?.OpenReadStream();
        return Ok(ApiResponse<AccountImportBatchResponseModel>.Ok((await service.PreviewAsync(request.Role, stream, token, photoStream, request.UniversityId)).ToResponseModel()));
    }
    [HttpGet("{batchId:guid}/rows/{rowNumber:int}/photo")]
    public async Task<IActionResult> Photo(Guid batchId, int rowNumber, CancellationToken token)
    {
        var photo = await service.PhotoAsync(batchId, rowNumber, token);
        return Ok(ApiResponse<UserPhotoResponseModel>.Ok(new(photo.Url, photo.ExpiresAt, photo.Revision)));
    }
    [HttpGet("{batchId:guid}")]
    public async Task<ActionResult<ApiResponse<AccountImportBatchResponseModel>>> Get(Guid batchId, CancellationToken token) =>
        Ok(ApiResponse<AccountImportBatchResponseModel>.Ok((await service.GetAsync(batchId, token)).ToResponseModel()));
    [HttpPost("{batchId:guid}/commit")]
    public async Task<ActionResult<ApiResponse<AccountImportBatchResponseModel>>> Commit(Guid batchId, AccountImportCommitRequestModel request, CancellationToken token) =>
        StatusCode(202, ApiResponse<AccountImportBatchResponseModel>.Ok((await service.CommitAsync(batchId, new(request.OperationId, request.ExpectedRevision), token)).ToResponseModel()));
    [HttpGet("{batchId:guid}/result-file")]
    public async Task<IActionResult> Results(Guid batchId, CancellationToken token) => Download(await service.ResultsAsync(batchId, token));
    [HttpPost("{batchId:guid}/credentials/download")]
    public async Task<IActionResult> Credentials(Guid batchId, CancellationToken token) => Download(await service.CredentialsAsync(batchId, token));
}
