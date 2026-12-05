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
public sealed class LecturerExamPapersController : ControllerBase
{
    private readonly ISealedExamPaperService _sealedExamPaperService;
    public LecturerExamPapersController(ISealedExamPaperService sealedExamPaperService)
    {
        _sealedExamPaperService = sealedExamPaperService;
    }

    [HttpPost("{id:guid}/seal")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Seal(Guid id, [FromHeader(Name = "If-Match")] string? revision, CancellationToken cancellationToken)
    {
        var result = await _sealedExamPaperService.SealAsync(id, ETagHelper.ParseIfMatch(revision, id), cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpGet("{id:guid}/versions/{versionId:guid}/questions/{questionId:guid}/images/{imageId:guid}")]
    public async Task<ActionResult<ApiResponse<ExamImageViewResponseModel>>> Image(Guid id, Guid versionId, Guid questionId, Guid imageId, CancellationToken cancellationToken)
    {
        var image = await _sealedExamPaperService.PreviewImageAsync(id, versionId, questionId, imageId, cancellationToken);
        return Ok(ApiResponse<ExamImageViewResponseModel>.Ok(image.ToResponseModel()));
    }

    [HttpGet("{id:guid}/versions/{versionId:guid}/scenario-audio")]
    public async Task<ActionResult<ApiResponse<PreviewAudioResponseModel>>> ScenarioAudio(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        var audio = await _sealedExamPaperService.PreviewScenarioAudioAsync(id, versionId, cancellationToken);
        return Ok(ApiResponse<PreviewAudioResponseModel>.Ok(new(audio.Url, audio.ExpiresAt)));
    }

    [HttpGet("versions")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>>> List(CancellationToken cancellationToken)
    {
        var result = await _sealedExamPaperService.ListAsync(false, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>.Ok(result.Select(v => v.ToResponseModel()).ToList()));
    }

    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Get(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        var metadata = await _sealedExamPaperService.GetOwnedVersionAsync(id, versionId, cancellationToken);
        return Respond(metadata.ToResponseModel());
    }

    [HttpGet("{id:guid}/versions/{versionId:guid}/preview")]
    public async Task<ActionResult<ApiResponse<SealedPaperPreviewResponseModel>>> Preview(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        var result = await _sealedExamPaperService.PreviewAsync(id, versionId, cancellationToken);
        return Ok(ApiResponse<SealedPaperPreviewResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("{id:guid}/versions/{versionId:guid}/draft")]
    public async Task<ActionResult<ApiResponse<ExamPaperResponseModel>>> Draft(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        var paper = (await _sealedExamPaperService.CreateDraftAsync(id, versionId, cancellationToken)).ToResponseModel();
        Response.Headers.ETag = paper.ETag;
        return Ok(ApiResponse<ExamPaperResponseModel>.Ok(paper));
    }

    [HttpGet("{id:guid}/versions/{versionId:guid}/questions/{questionId:guid}/audio")]
    public async Task<ActionResult<ApiResponse<PreviewAudioResponseModel>>> Audio(
        Guid id,
        Guid versionId,
        Guid questionId,
        [FromQuery] Guid? optionId,
        CancellationToken cancellationToken
    )
    {
        var audio = await _sealedExamPaperService.PreviewAudioAsync(id, versionId, questionId, optionId, cancellationToken);
        return Ok(ApiResponse<PreviewAudioResponseModel>.Ok(new(audio.Url, audio.ExpiresAt)));
    }

    [HttpPost("{id:guid}/versions/{versionId:guid}/handover")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Handover(
        Guid id,
        Guid versionId,
        [FromHeader(Name = "If-Match")] string? revision,
        CancellationToken cancellationToken
    )
    {
        var result = await _sealedExamPaperService.TransitionAsync(id, versionId, ETagHelper.ParseIfMatch(revision, versionId), true, cancellationToken);
        return Respond(result.ToResponseModel());
    }

    [HttpPost("{id:guid}/versions/{versionId:guid}/withdraw")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Withdraw(
        Guid id,
        Guid versionId,
        [FromHeader(Name = "If-Match")] string? revision,
        CancellationToken cancellationToken
    )
    {
        var result = await _sealedExamPaperService.TransitionAsync(id, versionId, ETagHelper.ParseIfMatch(revision, versionId), false, cancellationToken);
        return Respond(result.ToResponseModel());
    }

    private ActionResult<ApiResponse<SealedPaperMetadataResponseModel>> Respond(SealedPaperMetadataResponseModel v)
    {
        Response.Headers.ETag = v.ETag;
        return Ok(ApiResponse<SealedPaperMetadataResponseModel>.Ok(v));
    }
}
