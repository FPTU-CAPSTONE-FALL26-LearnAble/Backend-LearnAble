using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0")]
[Authorize(Roles = "Staff,Student,Lecturer,Examiner")]
[Route("api/v{version:apiVersion}/users/{userId:guid}/photo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UserPhotosController(IUserPhotoService service) : ControllerBase
{
    private static UserPhotoResponseModel Map(UserPhotoDto value) => new(value.Url, value.ExpiresAt, value.Revision, value.FaceCheck);
    [HttpGet]
    public async Task<IActionResult> Get(Guid userId, CancellationToken ct) => Ok(ApiResponse<UserPhotoResponseModel>.Ok(Map(await service.GetAsync(userId, ct))));
    [HttpPut, Authorize(Roles = "Staff")]
    [Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Set(Guid userId, [FromForm] UserPhotoUploadRequestModel request, CancellationToken ct)
    {
        await using var input = request.File.OpenReadStream();
        return Ok(ApiResponse<UserPhotoResponseModel>.Ok(Map(await service.SetAsync(userId, request.ExpectedRevision, request.File.FileName, input, ct))));
    }
    [HttpDelete, Authorize(Roles = "Staff")]
    public async Task<IActionResult> Delete(Guid userId, [FromQuery] Guid expectedRevision, CancellationToken ct)
    {
        await service.DeleteAsync(userId, expectedRevision, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }
}
