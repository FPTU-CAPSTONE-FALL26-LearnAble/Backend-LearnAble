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
public class MajorsController : ControllerBase
{
    private readonly IMajorService _majorService;

    public MajorsController(IMajorService majorService)
    {
        _majorService = majorService;
    }

    // GET /api/v1/majors?searchTerm=soft&departmentId=...&isActive=true&sortBy=majorName&fields=majorId,majorCode&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] MajorQueryRequestModel query)
    {
        var result = await _majorService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<MajorResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<MajorResponseModel>>> GetById(Guid id)
    {
        var major = await _majorService.GetByIdAsync(id);
        if (major is null)
            return NotFound(ApiResponse<MajorResponseModel>.Fail("Major not found"));

        return Ok(ApiResponse<MajorResponseModel>.Ok(major.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<MajorResponseModel>>> Create([FromBody] CreateMajorRequestModel request)
    {
        try
        {
            var created = await _majorService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<MajorResponseModel>.Ok(created.ToResponseModel(), "Major created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.MajorId }, response);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<MajorResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<MajorResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateMajorRequestModel request)
    {
        var updated = await _majorService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Major not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Major updated successfully"));
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _majorService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("Major not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Major deactivated successfully"));
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        var activated = await _majorService.ActivateAsync(id);
        if (!activated)
            return NotFound(ApiResponse<object?>.Fail("Major not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Major activated successfully"));
    }
}
