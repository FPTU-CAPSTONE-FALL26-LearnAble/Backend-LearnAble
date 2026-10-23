using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Examiner,Admin")]
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/examsubjects")]
public class ExamSubjectsController(IExamAuthoringService service) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IActionResult Respond(ExamSubjectResponseModel value) { Response.Headers.ETag = value.ETag; return Ok(ApiResponse<ExamSubjectResponseModel>.Ok(value)); }
    [HttpGet] public async Task<IActionResult> List([FromQuery] ExamQueryRequestModel query, CancellationToken ct) => Ok(ApiResponse<PagedResponseModel<ExamSubjectResponseModel>>.Ok((await service.GetExamSubjectsAsync(query.ToServiceDto(), ct)).ToResponseModel()));
    [HttpGet("{id:guid}")] public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Respond((await service.GetExamSubjectByIdAsync(id, ct)).ToResponseModel());
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ExamSubjectRequestModel request, CancellationToken ct)
    { var value = (await service.CreateExamSubjectAsync(request.ToServiceDto(), Actor, ct)).ToResponseModel(); Response.Headers.ETag = value.ETag; return CreatedAtAction(nameof(Get), new { id = value.ExamSubjectId, version = "1" }, ApiResponse<ExamSubjectResponseModel>.Ok(value, "Exam created successfully")); }
    [HttpPut("{id:guid}")] public async Task<IActionResult> Update(Guid id, [FromBody] ExamSubjectRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Respond((await service.UpdateExamSubjectAsync(id, request.ToServiceDto(), tag, Actor, ct)).ToResponseModel());
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    { await service.DeleteExamSubjectAsync(id, tag, Actor, ct); return Ok(ApiResponse<object?>.Ok(null, "Exam deleted successfully")); }
    [HttpPatch("{id:guid}/archive")] public async Task<IActionResult> Archive(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Respond((await service.ArchiveExamSubjectAsync(id, tag, Actor, ct)).ToResponseModel());
    [HttpGet("{id:guid}/papers")] public async Task<IActionResult> Papers(Guid id, CancellationToken ct) => Ok(ApiResponse<IReadOnlyList<ExamPaperResponseModel>>.Ok((await service.GetExamPapersAsync(id, ct)).Select(x => x.ToResponseModel()).ToList()));
    [HttpPost("{id:guid}/papers")]
    public async Task<IActionResult> CreatePaper(Guid id, [FromBody] ExamPaperRequestModel request, CancellationToken ct)
    { var value = (await service.CreateExamPaperAsync(id, request.ToServiceDto(), Actor, ct)).ToResponseModel(); Response.Headers.ETag = value.ETag; return CreatedAtAction("Get", "ExamPapers", new { id = value.ExamPaperId, version = "1" }, ApiResponse<ExamPaperResponseModel>.Ok(value, "Exam paper created successfully")); }
}
