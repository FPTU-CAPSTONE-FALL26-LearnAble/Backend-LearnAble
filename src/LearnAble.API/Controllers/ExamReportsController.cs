using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[StableErrorCodes]
[Authorize(Roles = "Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/exam-subjects/{id:guid}/report")]
public sealed class ExamReportsController(IExamReportService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<ExamReportOverviewResponseModel>>> Overview(Guid id, [FromQuery] ExamReportRequestModel query, CancellationToken token)
    {
        return Ok(ApiResponse<ExamReportOverviewResponseModel>.Ok((await service.OverviewAsync(id, query.ToServiceDto(), token)).ToResponseModel()));
    }
    [HttpGet("students")]
    public async Task<ActionResult<ApiResponse<ExamReportStudentsResponseModel>>> Students(Guid id, [FromQuery] ExamReportRequestModel query, CancellationToken token)
    {
        return Ok(ApiResponse<ExamReportStudentsResponseModel>.Ok((await service.StudentsAsync(id, query.ToServiceDto(), token)).ToResponseModel()));
    }
    [HttpGet("incidents")]
    public async Task<ActionResult<ApiResponse<ExamReportIncidentsResponseModel>>> Incidents(Guid id, [FromQuery] ExamReportRequestModel query, CancellationToken token)
    {
        return Ok(ApiResponse<ExamReportIncidentsResponseModel>.Ok((await service.IncidentsAsync(id, query.ToServiceDto(), token)).ToResponseModel()));
    }
    [HttpGet("export")]
    public async Task<IActionResult> Export(Guid id, [FromQuery] ExamReportRequestModel query, CancellationToken token,
        [FromQuery] string format = "xlsx", [FromQuery] string section = "students")
    {
        var file = await service.ExportAsync(id, query.ToServiceDto(), format, section, token);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
