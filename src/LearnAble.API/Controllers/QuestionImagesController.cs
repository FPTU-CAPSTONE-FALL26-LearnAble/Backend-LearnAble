using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[StableErrorCodes]
[ApiVersion("1.0")]
[Authorize(Roles = "Lecturer,Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/questions/{questionId:guid}/images")]
public sealed class QuestionImagesController : ControllerBase
{
    private readonly IQuestionImageService _service;

    public QuestionImagesController(IQuestionImageService service)
    {
        _service = service;
    }

    private ActionResult<ApiResponse<QuestionImagesResponseModel>> ResponseModel(QuestionImagesDto dto, int status = 200)
    {
        Response.Headers.ETag = QuestionImageETagHelper.Create(dto.QuestionId, dto.Revision);
        return StatusCode(status, ApiResponse<QuestionImagesResponseModel>.Ok(dto.ToResponseModel()));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<QuestionImagesResponseModel>>> Get(Guid questionId, CancellationToken cancellationToken)
    {
        return ResponseModel(await _service.GetAsync(questionId, cancellationToken));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<QuestionImagesResponseModel>), StatusCodes.Status201Created)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(QuestionImageSettings.MaxFileBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = QuestionImageSettings.MaxFileBytes + 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<QuestionImagesResponseModel>>> Upload(Guid questionId,
        [FromForm] UploadQuestionImageRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = QuestionImageETagHelper.Parse(ifMatch, questionId);
        await using var content = request.File.OpenReadStream();
        return ResponseModel(await _service.UploadAsync(questionId, revision, request.File.FileName, content, request.Description, cancellationToken), StatusCodes.Status201Created);
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPatch("{imageId:guid}")]
    public async Task<ActionResult<ApiResponse<QuestionImagesResponseModel>>> Describe(Guid questionId, Guid imageId,
        DescribeQuestionImageRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        return ResponseModel(await _service.DescribeAsync(questionId, imageId, QuestionImageETagHelper.Parse(ifMatch, questionId), request.Description, cancellationToken));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPut("order")]
    public async Task<ActionResult<ApiResponse<QuestionImagesResponseModel>>> Order(Guid questionId,
        OrderQuestionImagesRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        return ResponseModel(await _service.ReorderAsync(questionId, QuestionImageETagHelper.Parse(ifMatch, questionId), request.ImageIds, cancellationToken));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpDelete("{imageId:guid}")]
    public async Task<ActionResult<ApiResponse<QuestionImagesResponseModel>>> Delete(Guid questionId, Guid imageId,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        return ResponseModel(await _service.DeleteAsync(questionId, imageId, QuestionImageETagHelper.Parse(ifMatch, questionId), cancellationToken));
    }
}
