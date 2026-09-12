using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class SyllabiController : ControllerBase
{
    private readonly ISyllabusService _syllabusService;

    public SyllabiController(ISyllabusService syllabusService)
    {
        _syllabusService = syllabusService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] SyllabusQueryRequestModel query)
    {
        var result = await _syllabusService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<SyllabusResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<SyllabusResponseModel>>> GetById(Guid id)
    {
        var syllabus = await _syllabusService.GetByIdAsync(id);
        if (syllabus is null)
            return NotFound(ApiResponse<SyllabusResponseModel>.Fail("Syllabus not found"));

        return Ok(ApiResponse<SyllabusResponseModel>.Ok(syllabus.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SyllabusResponseModel>>> Create([FromBody] CreateSyllabusRequestModel request)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);

        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId)
            || roleClaim is null || !Enum.TryParse<UserRole>(roleClaim, out var role))
        {
            return Unauthorized(ApiResponse<SyllabusResponseModel>.Fail("Invalid token"));
        }

        try
        {
            var created = await _syllabusService.CreateAsync(request.ToServiceDto(userId, role));
            var response = ApiResponse<SyllabusResponseModel>.Ok(created.ToResponseModel(), "Syllabus created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.SyllabusId }, response);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<SyllabusResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<SyllabusResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateSyllabusRequestModel request)
    {
        var updated = await _syllabusService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Syllabus not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Syllabus updated successfully"));
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _syllabusService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("Syllabus not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Syllabus deactivated successfully"));
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        var activated = await _syllabusService.ActivateAsync(id);
        if (!activated)
            return NotFound(ApiResponse<object?>.Fail("Syllabus not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Syllabus activated successfully"));
    }
}
