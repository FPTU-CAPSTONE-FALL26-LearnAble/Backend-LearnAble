using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;
[Authorize(Roles = "Examiner,Admin")]
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/examtypes")]
public class ExamTypesController(IExamAuthoringService service) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken ct) => Ok(ApiResponse<IReadOnlyList<ExamTypeResponseModel>>.Ok((await service.GetExamTypesAsync(includeInactive, ct)).Select(x => x.ToResponseModel()).ToList()));
    [HttpGet("{id:guid}")] public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(ApiResponse<ExamTypeResponseModel>.Ok((await service.GetExamTypeByIdAsync(id, ct)).ToResponseModel()));
    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy), HttpPost]
    public async Task<IActionResult> Create([FromBody] ExamTypeRequestModel request, CancellationToken ct)
    { var value = (await service.SaveExamTypeAsync(null, request.ToServiceDto(), ct)).ToResponseModel(); return CreatedAtAction(nameof(Get), new { id = value.Id, version = "1" }, ApiResponse<ExamTypeResponseModel>.Ok(value, "Exam type created successfully")); }
    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy), HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] ExamTypeRequestModel request, CancellationToken ct) => Ok(ApiResponse<ExamTypeResponseModel>.Ok((await service.SaveExamTypeAsync(id, request.ToServiceDto(), ct)).ToResponseModel()));
    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy), HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    { await service.DeleteExamTypeAsync(id, ct); return Ok(ApiResponse<object?>.Ok(null, "Exam type deleted successfully")); }
}
