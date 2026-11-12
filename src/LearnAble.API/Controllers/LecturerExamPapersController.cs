using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;
[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/lecturer/exam-papers")]
public sealed class LecturerExamPapersController(ISealedExamPaperService service) : ControllerBase
{
    [HttpPost("{id:guid}/seal")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Seal(Guid id, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.SealAsync(id, ETagHelper.ParseIfMatch(revision, id), ct)).ToResponseModel());
    [HttpGet("versions")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>>> List(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>.Ok((await service.ListAsync(false, ct)).Select(v => v.ToResponseModel()).ToList()));
    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Get(Guid id, Guid versionId, CancellationToken ct)
    {
        var v = await service.GetAsync(versionId, false, ct);
        if (v.PaperId != id) return NotFound(ApiResponse<SealedPaperMetadataResponseModel>.Fail("Version not found."));
        return Respond(v.ToResponseModel());
    }
    [HttpGet("{id:guid}/versions/{versionId:guid}/preview")]
    public async Task<ActionResult<ApiResponse<SealedPaperPreviewResponseModel>>> Preview(Guid id, Guid versionId, CancellationToken ct)
        => Ok(ApiResponse<SealedPaperPreviewResponseModel>.Ok((await service.PreviewAsync(id, versionId, ct)).ToResponseModel()));
    [HttpPost("{id:guid}/versions/{versionId:guid}/draft")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Draft(Guid id, Guid versionId, CancellationToken ct)
    {
        var paper = (await service.CreateDraftAsync(id, versionId, ct)).ToResponseModel(); Response.Headers.ETag = paper.ETag;
        return Ok(ApiResponse<ExamPaperResponseModel>.Ok(paper));
    }
    [HttpGet("{id:guid}/versions/{versionId:guid}/questions/{questionId:guid}/audio")]
    public async Task<ActionResult<ApiResponse<PreviewAudioResponseModel>>> Audio(Guid id, Guid versionId, Guid questionId, [FromQuery] Guid? optionId, CancellationToken ct)
    {
        var audio = await service.PreviewAudioAsync(id, versionId, questionId, optionId, ct);
        return Ok(ApiResponse<PreviewAudioResponseModel>.Ok(new(audio.Url, audio.ExpiresAt)));
    }
    [HttpPost("{id:guid}/versions/{versionId:guid}/handover")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Handover(Guid id, Guid versionId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.TransitionAsync(id, versionId, ETagHelper.ParseIfMatch(revision, versionId), true, ct)).ToResponseModel());
    [HttpPost("{id:guid}/versions/{versionId:guid}/withdraw")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Withdraw(Guid id, Guid versionId, [FromHeader(Name = "If-Match")] string? revision, CancellationToken ct)
        => Respond((await service.TransitionAsync(id, versionId, ETagHelper.ParseIfMatch(revision, versionId), false, ct)).ToResponseModel());
    private ActionResult<ApiResponse<SealedPaperMetadataResponseModel>> Respond(SealedPaperMetadataResponseModel v)
    { Response.Headers.ETag = v.ETag; return Ok(ApiResponse<SealedPaperMetadataResponseModel>.Ok(v)); }
}
