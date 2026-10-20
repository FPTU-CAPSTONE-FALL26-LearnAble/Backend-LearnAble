using System.Security.Claims;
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
public class CurriculumsController : ControllerBase
{
    private readonly ICurriculumService _curriculumService;

    public CurriculumsController(ICurriculumService curriculumService)
    {
        _curriculumService = curriculumService;
    }

    // GET /api/v1/curriculums?searchTerm=SE&majorId=...&status=Active&intakeYear=2021&fields=curriculumId,curriculumCode&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] CurriculumQueryRequestModel query)
    {
        var result = await _curriculumService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<CurriculumResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<CurriculumResponseModel>>> GetById(Guid id)
    {
        var curriculum = await _curriculumService.GetByIdAsync(id);
        if (curriculum is null)
            return NotFound(ApiResponse<CurriculumResponseModel>.Fail("Curriculum not found"));

        return Ok(ApiResponse<CurriculumResponseModel>.Ok(curriculum.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CurriculumResponseModel>>> Create([FromBody] CreateCurriculumRequestModel request)
    {
        try
        {
            var created = await _curriculumService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<CurriculumResponseModel>.Ok(created.ToResponseModel(), "Curriculum created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.CurriculumId }, response);
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<CurriculumResponseModel>.Fail(ex.Message));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<CurriculumResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<CurriculumResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateCurriculumRequestModel request)
    {
        try
        {
            var updated = await _curriculumService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Curriculum not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Curriculum updated successfully"));
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object?>>> Archive(Guid id)
    {
        var archived = await _curriculumService.ArchiveAsync(id);
        if (!archived)
            return NotFound(ApiResponse<object?>.Fail("Curriculum not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Curriculum archived successfully"));
    }

    // Approving sets the curriculum Active and records who signed it off,
    // taken from the token rather than the request body.
    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/approve")]
    public async Task<ActionResult<ApiResponse<object?>>> Approve(Guid id)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var approvedBy))
            return Unauthorized(ApiResponse<object?>.Fail("Invalid token"));

        var approved = await _curriculumService.ApproveAsync(id, approvedBy);
        if (!approved)
            return NotFound(ApiResponse<object?>.Fail("Curriculum not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Curriculum approved successfully"));
    }
}
