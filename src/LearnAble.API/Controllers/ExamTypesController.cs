using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Security;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[Authorize(Roles = "Lecturer,Examiner,Staff,Admin")]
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
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExamTypeResponseModel>>>> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var types = await _examTypeService.GetExamTypesAsync(includeInactive, cancellationToken);
        var response = types.Select(type => type.ToResponseModel()).ToList();
        return Ok(ApiResponse<IReadOnlyList<ExamTypeResponseModel>>.Ok(response));
    }

    [HttpGet("{examTypeId:guid}")]
    public async Task<ActionResult<ApiResponse<ExamTypeResponseModel>>> Get(Guid examTypeId, CancellationToken cancellationToken)
    {
        var type = await _examTypeService.GetExamTypeByIdAsync(examTypeId, cancellationToken);
        return Ok(ApiResponse<ExamTypeResponseModel>.Ok(type.ToResponseModel()));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExamTypeResponseModel>>> Create([FromBody] ExamTypeRequestModel request, CancellationToken cancellationToken)
    {
        var type = await _examTypeService.SaveExamTypeAsync(null, request.ToServiceDto(), cancellationToken);
        var response = type.ToResponseModel();
        return CreatedAtAction(
            nameof(Get),
            new { examTypeId = response.ExamTypeId, version = "1" },
            ApiResponse<ExamTypeResponseModel>.Ok(response, "Exam type created successfully")
        );
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPut("{examTypeId:guid}")]
    public async Task<ActionResult<ApiResponse<ExamTypeResponseModel>>> Update(Guid examTypeId, [FromBody] ExamTypeRequestModel request, CancellationToken cancellationToken)
    {
        var type = await _examTypeService.SaveExamTypeAsync(examTypeId, request.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<ExamTypeResponseModel>.Ok(type.ToResponseModel()));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpDelete("{examTypeId:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid examTypeId, CancellationToken cancellationToken)
    {
        await _examTypeService.DeleteExamTypeAsync(examTypeId, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Exam type deleted successfully"));
    }
}
