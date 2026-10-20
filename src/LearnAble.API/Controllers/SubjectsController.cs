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
public class SubjectsController : ControllerBase
{
    private readonly ISubjectService _subjectService;

    public SubjectsController(ISubjectService subjectService)
    {
        _subjectService = subjectService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] SubjectQueryRequestModel query)
    {
        var result = await _subjectService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<SubjectResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<SubjectResponseModel>>> GetById(Guid id)
    {
        var subject = await _subjectService.GetByIdAsync(id);
        if (subject is null)
            return NotFound(ApiResponse<SubjectResponseModel>.Fail("Subject not found"));

        return Ok(ApiResponse<SubjectResponseModel>.Ok(subject.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SubjectResponseModel>>> Create([FromBody] CreateSubjectRequestModel request)
    {
        try
        {
            var created = await _subjectService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<SubjectResponseModel>.Ok(created.ToResponseModel(), "Subject created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.SubjectId }, response);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<SubjectResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<SubjectResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateSubjectRequestModel request)
    {
        var updated = await _subjectService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Subject not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Subject updated successfully"));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _subjectService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("Subject not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Subject deactivated successfully"));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        var activated = await _subjectService.ActivateAsync(id);
        if (!activated)
            return NotFound(ApiResponse<object?>.Fail("Subject not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Subject activated successfully"));
    }
}
