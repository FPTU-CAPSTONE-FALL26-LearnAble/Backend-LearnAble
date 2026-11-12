using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[ApiController, ApiVersion("1.0"), Authorize(Roles = "Examiner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/sealed-exam-papers")]
public sealed class SealedExamPapersController : ControllerBase
{
    private readonly ISealedExamPaperService _sealedExamPaperService;
    public SealedExamPapersController(ISealedExamPaperService sealedExamPaperService)
    {
        _sealedExamPaperService = sealedExamPaperService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>>> List(CancellationToken cancellationToken)
    {
        var result = await _sealedExamPaperService.ListAsync(true, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>.Ok(result.Select(v => v.ToResponseModel()).ToList()));
    }

    [HttpGet("{versionId:guid}")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Get(Guid versionId, CancellationToken cancellationToken)
    {
        var result = await _sealedExamPaperService.GetAsync(versionId, true, cancellationToken);
        return Ok(ApiResponse<SealedPaperMetadataResponseModel>.Ok(result.ToResponseModel()));
    }
}
