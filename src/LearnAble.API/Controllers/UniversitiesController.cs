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

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class UniversitiesController : ControllerBase
{
    private readonly IUniversityService _service;
    public UniversitiesController(IUniversityService service) => _service = service;
    [HttpGet] public async Task<IActionResult> GetAll([FromQuery] UniversityQueryRequestModel query) => Ok(ApiResponse<PagedResponseModel<UniversityResponseModel>>.Ok((await _service.GetAllAsync(query.ToServiceDto())).ToResponseModel()));
    [HttpGet("{id:guid}")] public async Task<ActionResult<ApiResponse<UniversityResponseModel>>> GetById(Guid id) { var item = await _service.GetByIdAsync(id); return item is null ? NotFound(ApiResponse<UniversityResponseModel>.Fail("University not found")) : Ok(ApiResponse<UniversityResponseModel>.Ok(item.ToResponseModel())); }
    [Authorize(Roles = "Admin")]
    [HttpPost] public async Task<ActionResult<ApiResponse<UniversityResponseModel>>> Create(CreateUniversityRequestModel request) { try { var item = await _service.CreateAsync(request.ToServiceDto()); return CreatedAtAction(nameof(GetById), new { id = item.UniversityId }, ApiResponse<UniversityResponseModel>.Ok(item.ToResponseModel(), "University created successfully")); } catch (DuplicateCodeException ex) { return Conflict(ApiResponse<UniversityResponseModel>.Fail(ex.Message)); } }
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")] public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, UpdateUniversityRequestModel request) => await _service.UpdateAsync(id, request.ToServiceDto()) ? Ok(ApiResponse<object?>.Ok(null, "University updated successfully")) : NotFound(ApiResponse<object?>.Fail("University not found"));
    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/deactivate")] public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id) => await _service.DeactivateAsync(id) ? Ok(ApiResponse<object?>.Ok(null, "University deactivated successfully")) : NotFound(ApiResponse<object?>.Fail("University not found"));
    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/activate")] public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id) => await _service.ActivateAsync(id) ? Ok(ApiResponse<object?>.Ok(null, "University activated successfully")) : NotFound(ApiResponse<object?>.Fail("University not found"));
}
