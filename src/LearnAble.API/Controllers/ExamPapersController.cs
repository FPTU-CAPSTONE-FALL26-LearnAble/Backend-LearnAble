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
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/exampapers")]
public class ExamPapersController(IExamAuthoringService service) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IActionResult Respond(ExamPaperResponseModel value) { Response.Headers.ETag = value.ETag; Response.Headers.CacheControl = "no-store"; return Ok(ApiResponse<ExamPaperResponseModel>.Ok(value)); }
    [HttpGet("{id:guid}")] public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Respond((await service.GetExamPaperByIdAsync(id, ct)).ToResponseModel());
    [HttpPut("{id:guid}")] public async Task<IActionResult> Update(Guid id, [FromBody] ExamPaperRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Respond((await service.UpdateExamPaperAsync(id, request.ToServiceDto(), tag, Actor, ct)).ToResponseModel());
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    { await service.DeleteExamPaperAsync(id, tag, Actor, ct); return Ok(ApiResponse<object?>.Ok(null, "Exam paper deleted successfully")); }
    [HttpGet("{id:guid}/available-questions")]
    public async Task<IActionResult> Available(Guid id, [FromQuery] AvailableQuestionQueryRequestModel query, CancellationToken ct)
    { Response.Headers.CacheControl = "no-store"; return Ok(ApiResponse<PagedResponseModel<AvailableExamQuestionResponseModel>>.Ok((await service.GetAvailableQuestionsAsync(id, query.ToServiceDto(), ct)).ToResponseModel())); }
    [HttpPut("{id:guid}/questions")] public async Task<IActionResult> Questions(Guid id, [FromBody] SetExamQuestionsRequestModel request, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Respond((await service.SetExamQuestionsAsync(id, request.ToServiceDto(), tag, Actor, ct)).ToResponseModel());
    [HttpGet("{id:guid}/preview")]
    public async Task<IActionResult> Preview(Guid id, [FromQuery] bool simulateShuffle, CancellationToken ct)
    { Response.Headers.CacheControl = "no-store"; return Ok(ApiResponse<ExamPreviewResponseModel>.Ok((await service.GetExamPreviewAsync(id, simulateShuffle, ct)).ToResponseModel())); }
    [HttpPatch("{id:guid}/publish")] public async Task<IActionResult> Publish(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Respond((await service.PublishExamPaperAsync(id, tag, Actor, ct)).ToResponseModel());
    [HttpPatch("{id:guid}/archive")] public async Task<IActionResult> Archive(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct) => Respond((await service.ArchiveExamPaperAsync(id, tag, Actor, ct)).ToResponseModel());
    [HttpPost("{id:guid}/versions")]
    public async Task<IActionResult> Version(Guid id, [FromHeader(Name = "If-Match")] string? tag, CancellationToken ct)
    { var value = (await service.CreateExamPaperVersionAsync(id, tag, Actor, ct)).ToResponseModel(); Response.Headers.ETag = value.ETag; return CreatedAtAction(nameof(Get), new { id = value.ExamPaperId, version = "1" }, ApiResponse<ExamPaperResponseModel>.Ok(value, "Exam paper version created successfully")); }
}
