using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

// Compatibility route; all authorization, storage and concurrency rules are shared.
[ApiController, ApiVersion("1.0")]
[Authorize(Roles = "Staff,Student,Lecturer,Examiner")]
[Route("api/v{version:apiVersion}/students/{studentId:guid}/photo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentPhotosController(IUserPhotoService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid studentId, CancellationToken ct) =>
        Ok(ApiResponse<UserPhotoResponseModel>.Ok(Map(await service.GetAsync(studentId, ct, studentOnly: true))));

    [HttpPut, Authorize(Roles = "Staff")]
    [Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Set(Guid studentId, [FromForm] UserPhotoUploadRequestModel request, CancellationToken ct)
    {
        await using var input = request.File.OpenReadStream();
        return Ok(ApiResponse<UserPhotoResponseModel>.Ok(Map(await service.SetAsync(studentId, request.ExpectedRevision,
            request.File.FileName, input, ct, studentOnly: true))));
    }

    [HttpDelete, Authorize(Roles = "Staff")]
    public async Task<IActionResult> Delete(Guid studentId, [FromQuery] Guid expectedRevision, CancellationToken ct)
    {
        await service.DeleteAsync(studentId, expectedRevision, ct, studentOnly: true);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    private static UserPhotoResponseModel Map(LearnAble.BE.Services.DTOs.UserPhotoDto value) => new(value.Url, value.ExpiresAt, value.Revision, value.FaceCheck);
}
