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
public class CourseSectionsController : ControllerBase
{
    private readonly ICourseSectionService _courseSectionService;

    public CourseSectionsController(ICourseSectionService courseSectionService)
    {
        _courseSectionService = courseSectionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] CourseSectionQueryRequestModel query)
    {
        var result = await _courseSectionService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<CourseSectionResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<CourseSectionResponseModel>>> GetById(Guid id)
    {
        var section = await _courseSectionService.GetByIdAsync(id);
        if (section is null)
            return NotFound(ApiResponse<CourseSectionResponseModel>.Fail("Course section not found"));

        return Ok(ApiResponse<CourseSectionResponseModel>.Ok(section.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CourseSectionResponseModel>>> Create([FromBody] CreateCourseSectionRequestModel request)
    {
        try
        {
            var created = await _courseSectionService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<CourseSectionResponseModel>.Ok(created.ToResponseModel(), "Course section created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.SectionId }, response);
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<CourseSectionResponseModel>.Fail(ex.Message));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<CourseSectionResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<CourseSectionResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateCourseSectionRequestModel request)
    {
        try
        {
            var updated = await _courseSectionService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Course section not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Course section updated successfully"));
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<object?>.Fail(ex.Message));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/open")]
    public async Task<ActionResult<ApiResponse<object?>>> Open(Guid id)
    {
        var opened = await _courseSectionService.OpenAsync(id);
        if (!opened)
            return NotFound(ApiResponse<object?>.Fail("Course section not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Course section opened successfully"));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/close")]
    public async Task<ActionResult<ApiResponse<object?>>> Close(Guid id)
    {
        var closed = await _courseSectionService.CloseAsync(id);
        if (!closed)
            return NotFound(ApiResponse<object?>.Fail("Course section not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Course section closed successfully"));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<object?>>> Cancel(Guid id)
    {
        var cancelled = await _courseSectionService.CancelAsync(id);
        if (!cancelled)
            return NotFound(ApiResponse<object?>.Fail("Course section not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Course section cancelled successfully"));
    }
}
