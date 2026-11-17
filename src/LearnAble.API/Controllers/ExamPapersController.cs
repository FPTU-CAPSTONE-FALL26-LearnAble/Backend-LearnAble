using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[Authorize(Roles = "Lecturer,Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/exampapers")]
public class ExamPapersController : ControllerBase
{
    private readonly IExamAuthoringService _examAuthoringService;
    public ExamPapersController(IExamAuthoringService examAuthoringService)
    {
        _examAuthoringService = examAuthoringService;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Get(Guid id, CancellationToken cancellationToken)
    {
        var paper = await _examAuthoringService.GetExamPaperByIdAsync(id, cancellationToken);
        return Respond(paper.ToResponseModel());
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Update(
        Guid id,
        [FromBody] ExamPaperRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken
    )
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var paper = await _examAuthoringService.UpdateExamPaperAsync(id, request.ToServiceDto(), revision, CurrentUserId, cancellationToken);
        return Respond(paper.ToResponseModel());
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        await _examAuthoringService.DeleteExamPaperAsync(id, revision, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Exam paper deleted successfully"));
    }

    [HttpGet("{id:guid}/available-questions")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<AvailableExamQuestionResponseModel>>>> Available(Guid id, [FromQuery] AvailableQuestionQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _examAuthoringService.GetAvailableQuestionsAsync(id, query.ToServiceDto(), cancellationToken);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<PagedResponseModel<AvailableExamQuestionResponseModel>>.Ok(response));
    }

    [HttpPut("{id:guid}/questions")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Questions(
        Guid id,
        [FromBody] SetExamQuestionsRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken
    )
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var paper = await _examAuthoringService.SetExamQuestionsAsync(id, request.ToServiceDto(), revision, CurrentUserId, cancellationToken);
        return Respond(paper.ToResponseModel());
    }

    [HttpGet("{id:guid}/preview")]
    public async Task<ActionResult<ApiResponse<ExamPreviewResponseModel>>> Preview(Guid id, [FromQuery] bool simulateShuffle, CancellationToken cancellationToken)
    {
        var preview = await _examAuthoringService.GetExamPreviewAsync(id, simulateShuffle, cancellationToken);
        return Ok(ApiResponse<ExamPreviewResponseModel>.Ok(preview.ToResponseModel()));
    }

    [HttpPatch("{id:guid}/publish")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Publish(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var paper = await _examAuthoringService.PublishExamPaperAsync(id, revision, CurrentUserId, cancellationToken);
        return Respond(paper.ToResponseModel());
    }

    [HttpPatch("{id:guid}/archive")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Archive(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var paper = await _examAuthoringService.ArchiveExamPaperAsync(id, revision, CurrentUserId, cancellationToken);
        return Respond(paper.ToResponseModel());
    }

    [HttpPost("{id:guid}/versions")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Version(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var paper = await _examAuthoringService.CreateExamPaperVersionAsync(id, revision, CurrentUserId, cancellationToken);
        var response = paper.ToResponseModel();
        Response.Headers.ETag = response.ETag;
        return CreatedAtAction(nameof(Get), new { id = response.ExamPaperId, version = "1" }, ApiResponse<ExamPaperResponseModel>.Ok(response, "Exam paper version created successfully"));
    }

    private ActionResult<ApiResponse<ExamPaperResponseModel>> Respond(ExamPaperResponseModel response)
    {
        Response.Headers.ETag = response.ETag;
        return Ok(ApiResponse<ExamPaperResponseModel>.Ok(response));
    }
}
