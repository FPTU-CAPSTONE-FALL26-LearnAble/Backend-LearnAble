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
public class LecturerProfilesController : ControllerBase
{
    private readonly ILecturerProfileService _profileService;

    public LecturerProfilesController(ILecturerProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] LecturerProfileQueryRequestModel query)
    {
        var result = await _profileService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<LecturerProfileResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<LecturerProfileResponseModel>>> GetById(Guid id)
    {
        var profile = await _profileService.GetByIdAsync(id);
        if (profile is null)
            return NotFound(ApiResponse<LecturerProfileResponseModel>.Fail("Lecturer profile not found"));

        return Ok(ApiResponse<LecturerProfileResponseModel>.Ok(profile.ToResponseModel()));
    }

    // Attaches a profile to an existing lecturer: one profile per user.
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<LecturerProfileResponseModel>>> Create([FromBody] CreateLecturerProfileRequestModel request)
    {
        try
        {
            var created = await _profileService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<LecturerProfileResponseModel>.Ok(created.ToResponseModel(), "Lecturer profile created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.UserId, version = "1" }, response);
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<LecturerProfileResponseModel>.Fail(ex.Message));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<LecturerProfileResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateProfileException ex)
        {
            return Conflict(ApiResponse<LecturerProfileResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateLecturerProfileRequestModel request)
    {
        try
        {
            var updated = await _profileService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Lecturer profile not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Lecturer profile updated successfully"));
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id)
    {
        var deleted = await _profileService.DeleteAsync(id);
        if (!deleted)
            return NotFound(ApiResponse<object?>.Fail("Lecturer profile not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Lecturer profile deleted successfully"));
    }
}
