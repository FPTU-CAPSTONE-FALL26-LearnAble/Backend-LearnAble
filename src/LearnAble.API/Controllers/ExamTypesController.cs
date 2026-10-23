using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[Authorize(Roles = "Examiner,Admin")]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/examtypes")]
public class ExamTypesController : ControllerBase
{
    private readonly IExamTypeService _examTypeService;

    public ExamTypesController(IExamTypeService examTypeService)
    {
        _examTypeService = examTypeService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExamTypeResponseModel>>>> List(
        [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var types = await _examTypeService.GetExamTypesAsync(includeInactive, cancellationToken);
        var response = types.Select(type => type.ToResponseModel()).ToList();
        return Ok(ApiResponse<IReadOnlyList<ExamTypeResponseModel>>.Ok(response));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamTypeResponseModel>>> Get(Guid id, CancellationToken cancellationToken)
    {
        var type = await _examTypeService.GetExamTypeByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<ExamTypeResponseModel>.Ok(type.ToResponseModel()));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExamTypeResponseModel>>> Create(
        [FromBody] ExamTypeRequestModel request, CancellationToken cancellationToken)
    {
        var type = await _examTypeService.SaveExamTypeAsync(null, request.ToServiceDto(), cancellationToken);
        var response = type.ToResponseModel();
        return CreatedAtAction(nameof(Get), new { id = response.Id, version = "1" },
            ApiResponse<ExamTypeResponseModel>.Ok(response, "Exam type created successfully"));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamTypeResponseModel>>> Update(
        Guid id, [FromBody] ExamTypeRequestModel request, CancellationToken cancellationToken)
    {
        var type = await _examTypeService.SaveExamTypeAsync(id, request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<ExamTypeResponseModel>.Ok(type.ToResponseModel()));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _examTypeService.DeleteExamTypeAsync(id, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Exam type deleted successfully"));
    }
}
