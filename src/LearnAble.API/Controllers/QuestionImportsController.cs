using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Questions.Import;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/subjects/{subjectId:guid}/questions/import")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QuestionImportsController : ControllerBase
{
    private readonly IQuestionImportService _service;

    public QuestionImportsController(IQuestionImportService service)
    {
        _service = service;
    }

    [HttpGet("template")]
    public async Task<IActionResult> GetTemplate(Guid subjectId, CancellationToken cancellationToken, [FromQuery] Guid? examPaperId = null, [FromQuery] LearnAble.BE.Services.Enums.QuestionPurpose? purpose = null)
    {
        var template = await _service.GetTemplateAsync(subjectId, cancellationToken, examPaperId, purpose);
        return File(template.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", template.FileName);
    }

    [HttpPost("validate")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(QuestionImportWorkbook.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = QuestionImportWorkbook.MaximumRequestBytes)]
    public async Task<ActionResult<ApiResponse<QuestionImportValidationResponseModel>>> Validate(
        Guid subjectId, [FromForm] QuestionImportValidationRequestModel request, CancellationToken cancellationToken)
    {
        await using var input = request.File.OpenReadStream();
        var result = await _service.ValidateAsync(subjectId, request.File.FileName, input, cancellationToken, request.ExamPaperId);
        return Ok(ApiResponse<QuestionImportValidationResponseModel>.Ok(result.ToResponseModel(), "Workbook validation completed"));
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(QuestionImportWorkbook.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = QuestionImportWorkbook.MaximumRequestBytes)]
    public async Task<ActionResult<ApiResponse<QuestionImportResponseModel>>> Import(
        Guid subjectId, [FromForm] QuestionImportRequestModel request, CancellationToken cancellationToken)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var input = request.File.OpenReadStream();
        var result = await _service.ImportAsync(request.ToServiceDto(subjectId, actorId), request.File.FileName, input, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<QuestionImportResponseModel>.Ok(result.ToResponseModel(), "Questions imported as Draft successfully"));
    }
}
