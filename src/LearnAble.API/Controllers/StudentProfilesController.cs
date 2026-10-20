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
public class StudentProfilesController : ControllerBase
{
    private readonly IStudentProfileService _profileService;

    public StudentProfilesController(IStudentProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] StudentProfileQueryRequestModel query)
    {
        var result = await _profileService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<StudentProfileResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<StudentProfileResponseModel>>> GetById(Guid id)
    {
        var profile = await _profileService.GetByIdAsync(id);
        if (profile is null)
            return NotFound(ApiResponse<StudentProfileResponseModel>.Fail("Student profile not found"));

        return Ok(ApiResponse<StudentProfileResponseModel>.Ok(profile.ToResponseModel()));
    }

    // Attaches a profile to an existing student: one profile per user.
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<StudentProfileResponseModel>>> Create([FromBody] CreateStudentProfileRequestModel request)
    {
        try
        {
            var created = await _profileService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<StudentProfileResponseModel>.Ok(created.ToResponseModel(), "Student profile created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.StudentProfileId }, response);
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<StudentProfileResponseModel>.Fail(ex.Message));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<StudentProfileResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateProfileException ex)
        {
            return Conflict(ApiResponse<StudentProfileResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateStudentProfileRequestModel request)
    {
        try
        {
            var updated = await _profileService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Student profile not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Student profile updated successfully"));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/enrollment-status")]
    public async Task<ActionResult<ApiResponse<object?>>> ChangeEnrollmentStatus(Guid id, [FromBody] ChangeEnrollmentStatusRequestModel request)
    {
        var changed = await _profileService.ChangeEnrollmentStatusAsync(id, request.Status);
        if (!changed)
            return NotFound(ApiResponse<object?>.Fail("Student profile not found"));

        return Ok(ApiResponse<object?>.Ok(null, $"Enrollment status changed to {request.Status}"));
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id)
    {
        var deleted = await _profileService.DeleteAsync(id);
        if (!deleted)
            return NotFound(ApiResponse<object?>.Fail("Student profile not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Student profile deleted successfully"));
    }
}
