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
public sealed class SealedExamPapersController(ISealedExamPaperService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>>> List(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<SealedPaperMetadataResponseModel>>.Ok((await service.ListAsync(true, ct)).Select(v => v.ToResponseModel()).ToList()));
    [HttpGet("{versionId:guid}")]
    public async Task<ActionResult<ApiResponse<SealedPaperMetadataResponseModel>>> Get(Guid versionId, CancellationToken ct)
        => Ok(ApiResponse<SealedPaperMetadataResponseModel>.Ok((await service.GetAsync(versionId, true, ct)).ToResponseModel()));
}
