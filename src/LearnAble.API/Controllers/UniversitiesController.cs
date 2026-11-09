using LearnAble.BE.Services.Security;
using LearnAble.BE.Services.Enums;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[Authorize]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class UniversitiesController : ControllerBase
{
    private readonly IUniversityService _service;
    private readonly IStaffAcademicService _academicService;
    public UniversitiesController(IUniversityService service, IStaffAcademicService academicService)
    {
        _service = service;
        _academicService = academicService;
    }
    [AllowAnonymous]
    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] UniversityLookupRequestModel request)
    {
        var result = await _service.GetPublicLookupAsync(request.PageNumber, request.PageSize);
        return Ok(ApiResponse<PagedResponseModel<UniversityLookupResponseModel>>.Ok(result.ToResponseModel()));
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] UniversityQueryRequestModel query)
    {
        return Ok(ApiResponse<PagedResponseModel<UniversityResponseModel>>.Ok((await _service.GetAllAsync(query.ToServiceDto())).ToResponseModel()));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UniversityResponseModel>>> GetById(Guid id)
    {
        var item = await _service.GetByIdAsync(id);
        return item is null ? NotFound(ApiResponse<UniversityResponseModel>.Fail("University not found")) : Ok(ApiResponse<UniversityResponseModel>.Ok(item.ToResponseModel()));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UniversityResponseModel>>> Create(CreateUniversityRequestModel request)
    {
        var item = await _service.CreateAsync(request.ToServiceDto());
        return CreatedAtAction(nameof(GetById), new { id = item.UniversityId }, ApiResponse<UniversityResponseModel>.Ok(item.ToResponseModel(), "University created successfully"));
    }

    [Authorize(Roles = "Staff,Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, UpdateUniversityRequestModel request)
    {
        return await _service.UpdateAsync(id, request.ToServiceDto()) ? Ok(ApiResponse<object?>.Ok(null, "University updated successfully")) : NotFound(ApiResponse<object?>.Fail("University not found"));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        return await _service.DeactivateAsync(id) ? Ok(ApiResponse<object?>.Ok(null, "University deactivated successfully")) : NotFound(ApiResponse<object?>.Fail("University not found"));
    }

    [Authorize(Policy = UniversityPrivileges.SystemAdministrationPolicy)]
    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        return await _service.ActivateAsync(id) ? Ok(ApiResponse<object?>.Ok(null, "University activated successfully")) : NotFound(ApiResponse<object?>.Fail("University not found"));
    }
    [HttpGet("{universityId:guid}/default-exam-policy")]
    [Authorize(Roles = "Staff,Examiner")]
    public async Task<IActionResult> GetPolicy(Guid universityId, CancellationToken ct)
    {
        var result = await _academicService.GetPolicyAsync(universityId, ct);
        Response.Headers.ETag = StaffManagementETagHelper.Create(universityId, result.Revision);
        return Ok(ApiResponse<UniversityExamPolicyResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPut("{universityId:guid}/default-exam-policy")]
    [Authorize(Roles = "Staff")]
    public async Task<IActionResult> SetPolicy(Guid universityId, UniversityExamPolicyRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _academicService.SetPolicyAsync(universityId, request.ToServiceDto(), StaffManagementETagHelper.Parse(ifMatch, universityId), ct);
        Response.Headers.ETag = StaffManagementETagHelper.Create(universityId, result.Revision);
        return Ok(ApiResponse<UniversityExamPolicyResponseModel>.Ok(result.ToResponseModel(), "Exam defaults updated successfully"));
    }

}
