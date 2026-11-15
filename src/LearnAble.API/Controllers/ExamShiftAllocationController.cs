using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams.Import;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Examiner")]
[Route("api/v{version:apiVersion}/exam-shifts/{shiftId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamShiftAllocationController : ControllerBase
{
    private readonly IExamShiftAllocationService _service;

    public ExamShiftAllocationController(IExamShiftAllocationService service)
    {
        _service = service;
    }

    [HttpPost("allocation/preview")]
    public async Task<ActionResult<ApiResponse<ExamShiftAllocationPlanResponseModel>>> Preview(
        Guid shiftId, ExamShiftAllocationRequestModel request, CancellationToken cancellationToken)
    {
        var result = (await _service.PreviewAsync(shiftId, request.ToServiceDto(), cancellationToken)).ToResponseModel();
        Response.Headers.ETag = result.ETag;
        return Ok(ApiResponse<ExamShiftAllocationPlanResponseModel>.Ok(result));
    }

    [HttpPost("allocation")]
    public async Task<ActionResult<ApiResponse<ExamShiftAllocationAppliedResponseModel>>> Apply(
        Guid shiftId, ApplyExamShiftAllocationRequestModel request, [FromHeader(Name = "If-Match")] string? revision,
        CancellationToken cancellationToken)
    {
        var result = (await _service.ApplyAsync(shiftId, request.ToServiceDto(), request.ExpectedPlanHash,
            ETagHelper.ParseIfMatch(revision, shiftId), cancellationToken)).ToResponseModel();
        Response.Headers.ETag = result.ETag;
        return Ok(ApiResponse<ExamShiftAllocationAppliedResponseModel>.Ok(result, "Shared shift allocation applied"));
    }

    [HttpGet("invigilator-candidates")]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamInvigilatorCandidateResponseModel>>>> Candidates(
        Guid shiftId, [FromQuery] ExamInvigilatorQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.GetCandidatesAsync(shiftId, new ExamInvigilatorQuery(query.Page, query.PageSize, query.Search), cancellationToken);
        return Ok(ApiResponse<PagedResponseModel<ExamInvigilatorCandidateResponseModel>>.Ok(result.ToResponseModel()));
    }

    [HttpGet("invigilator-import/template")]
    public async Task<IActionResult> Template(Guid shiftId, CancellationToken cancellationToken)
    {
        var result = await _service.GetTemplateAsync(shiftId, cancellationToken);
        return File(result.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.FileName);
    }

    [HttpPost("invigilator-import/validate")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ExamInvigilatorImportWorkbook.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ExamInvigilatorImportWorkbook.MaximumRequestBytes)]
    public async Task<ActionResult<ApiResponse<ExamInvigilatorImportValidationResponseModel>>> ValidateImport(
        Guid shiftId, [FromForm] ExamInvigilatorImportRequestModel request, CancellationToken cancellationToken)
    {
        await using var input = request.File.OpenReadStream();
        var result = await _service.ValidateImportAsync(shiftId, request.File.FileName, input, cancellationToken);
        return Ok(ApiResponse<ExamInvigilatorImportValidationResponseModel>.Ok(result.ToResponseModel()));
    }
}
