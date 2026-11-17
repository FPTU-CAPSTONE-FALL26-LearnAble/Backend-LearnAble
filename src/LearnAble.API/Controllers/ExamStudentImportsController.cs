using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exams.Import;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Examiner,Lecturer")]
[Route("api/v{version:apiVersion}/examsubjects/{examSubjectId:guid}/student-import")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamStudentImportsController : ControllerBase
{
    private readonly IExamStudentImportService _service;
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public ExamStudentImportsController(IExamStudentImportService service)
    {
        _service = service;
    }

    [HttpGet("template")]
    public async Task<IActionResult> GetTemplate(Guid examSubjectId, CancellationToken cancellationToken)
    {
        var template = await _service.GetTemplateAsync(examSubjectId, ActorId, cancellationToken);
        return File(template.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", template.FileName);
    }

    [HttpPost("validate")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ExamStudentImportWorkbook.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ExamStudentImportWorkbook.MaximumRequestBytes)]
    public async Task<ActionResult<ApiResponse<ExamStudentImportValidationResponseModel>>> Validate(
        Guid examSubjectId, [FromForm] ExamStudentImportRequestModel request, CancellationToken cancellationToken)
    {
        await using var input = request.File.OpenReadStream();
        var result = await _service.ValidateAsync(examSubjectId, ActorId, request.File.FileName, input, cancellationToken);
        return Ok(ApiResponse<ExamStudentImportValidationResponseModel>.Ok(result.ToResponseModel(), "Student workbook validation completed"));
    }
}
