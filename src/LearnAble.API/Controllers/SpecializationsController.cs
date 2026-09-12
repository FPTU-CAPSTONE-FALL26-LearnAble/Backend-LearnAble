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
public class SpecializationsController : ControllerBase
{
    private readonly ISpecializationService _specializationService;

    public SpecializationsController(ISpecializationService specializationService)
    {
        _specializationService = specializationService;
    }

    // GET /api/v1/specializations?searchTerm=web&majorId=...&isActive=true&fields=specializationId,specializationCode&pageNumber=1&pageSize=10
    // Note: specialization codes are unique per major, not globally.
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] SpecializationQueryRequestModel query)
    {
        var result = await _specializationService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<SpecializationResponseModel>>.Ok(mapped));
        }

        var requestedFields = query.Fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var shapedItems = mapped.Items
            .Select(item => FieldSelector.Select(item, requestedFields))
            .ToList();

        var shapedResponse = new
        {
            items = shapedItems,
            mapped.PageNumber,
            mapped.PageSize,
            mapped.TotalCount,
            mapped.TotalPages,
            mapped.HasPreviousPage,
            mapped.HasNextPage
        };

        return Ok(ApiResponse<object>.Ok(shapedResponse));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<SpecializationResponseModel>>> GetById(Guid id)
    {
        var specialization = await _specializationService.GetByIdAsync(id);
        if (specialization is null)
            return NotFound(ApiResponse<SpecializationResponseModel>.Fail("Specialization not found"));

        return Ok(ApiResponse<SpecializationResponseModel>.Ok(specialization.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SpecializationResponseModel>>> Create([FromBody] CreateSpecializationRequestModel request)
    {
        try
        {
            var created = await _specializationService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<SpecializationResponseModel>.Ok(created.ToResponseModel(), "Specialization created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.SpecializationId }, response);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<SpecializationResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<SpecializationResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateSpecializationRequestModel request)
    {
        var updated = await _specializationService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Specialization not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Specialization updated successfully"));
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _specializationService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("Specialization not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Specialization deactivated successfully"));
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        var activated = await _specializationService.ActivateAsync(id);
        if (!activated)
            return NotFound(ApiResponse<object?>.Fail("Specialization not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Specialization activated successfully"));
    }
}
