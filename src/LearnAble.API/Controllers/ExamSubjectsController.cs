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
[Route("api/v{version:apiVersion}/examsubjects")]
public class ExamSubjectsController : ControllerBase
{
    private readonly IExamAuthoringService _examAuthoringService;
    public ExamSubjectsController(IExamAuthoringService examAuthoringService)
    {
        _examAuthoringService = examAuthoringService;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamSubjectResponseModel>>>> List([FromQuery] ExamQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _examAuthoringService.GetExamSubjectsAsync(query.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<PagedResponseModel<ExamSubjectResponseModel>>.Ok(result.ToResponseModel()));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamSubjectResponseModel>>> Get(Guid id, CancellationToken cancellationToken)
    {
        var subject = await _examAuthoringService.GetExamSubjectByIdAsync(id, cancellationToken);
        return Respond(subject.ToResponseModel());
    }

    [HttpGet("{id:guid}/camera-policy")]
    public async Task<ActionResult<ApiResponse<ExamCameraPolicyResponseModel>>> GetCameraPolicy(Guid id, CancellationToken cancellationToken)
    {
        var result = await _examAuthoringService.GetExamSubjectByIdAsync(id, cancellationToken);
        var response = result.ToCameraPolicyResponseModel();
        Response.Headers.ETag = response.ETag;
        return Ok(ApiResponse<ExamCameraPolicyResponseModel>.Ok(response));
    }

    [HttpPut("{id:guid}/camera-policy")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamCameraPolicyResponseModel>>> UpdateCameraPolicy(
        Guid id,
        [FromBody] ExamCameraPolicyRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken
    )
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var result = await _examAuthoringService.UpdateCameraPolicyAsync(id, request.ToServiceDto(), revision, CurrentUserId, cancellationToken);
        var response = result.ToCameraPolicyResponseModel();
        Response.Headers.ETag = response.ETag;
        return Ok(ApiResponse<ExamCameraPolicyResponseModel>.Ok(response, "Camera policy updated successfully"));
    }

    [HttpPost]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamSubjectResponseModel>>> Create([FromBody] ExamSubjectRequestModel request, CancellationToken cancellationToken)
    {
        var subject = await _examAuthoringService.CreateExamSubjectAsync(request.ToServiceDto(), CurrentUserId, cancellationToken);
        var response = subject.ToResponseModel();
        Response.Headers.ETag = response.ETag;
        return CreatedAtAction(nameof(Get), new { id = response.ExamSubjectId, version = "1" }, ApiResponse<ExamSubjectResponseModel>.Ok(response, "Exam created successfully"));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamSubjectResponseModel>>> Update(
        Guid id,
        [FromBody] ExamSubjectRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken
    )
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var subject = await _examAuthoringService.UpdateExamSubjectAsync(id, request.ToServiceDto(), revision, CurrentUserId, cancellationToken);
        return Respond(subject.ToResponseModel());
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        await _examAuthoringService.DeleteExamSubjectAsync(id, revision, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Exam deleted successfully"));
    }

    [HttpPatch("{id:guid}/archive")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamSubjectResponseModel>>> Archive(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, id);
        var subject = await _examAuthoringService.ArchiveExamSubjectAsync(id, revision, CurrentUserId, cancellationToken);
        return Respond(subject.ToResponseModel());
    }

    [HttpGet("{id:guid}/papers")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExamPaperResponseModel>>>> Papers(Guid id, CancellationToken cancellationToken)
    {
        var papers = await _examAuthoringService.GetExamPapersAsync(id, cancellationToken);
        var response = papers.Select(paper => paper.ToResponseModel()).ToList();
        return Ok(ApiResponse<IReadOnlyList<ExamPaperResponseModel>>.Ok(response));
    }

    [HttpPost("{id:guid}/papers")]
    [Authorize(Roles = "Lecturer")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> CreatePaper(Guid id, [FromBody] ExamPaperRequestModel request, CancellationToken cancellationToken)
    {
        var paper = await _examAuthoringService.CreateExamPaperAsync(id, request.ToServiceDto(), CurrentUserId, cancellationToken);
        var response = paper.ToResponseModel();
        Response.Headers.ETag = response.ETag;
        return CreatedAtAction("Get", "ExamPapers", new { id = response.ExamPaperId, version = "1" }, ApiResponse<ExamPaperResponseModel>.Ok(response, "Exam paper created successfully"));
    }

    private ActionResult<ApiResponse<ExamSubjectResponseModel>> Respond(ExamSubjectResponseModel response)
    {
        Response.Headers.ETag = response.ETag;
        return Ok(ApiResponse<ExamSubjectResponseModel>.Ok(response));
    }
}
