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
public class SemestersController : ControllerBase
{
    private readonly ISemesterService _semesterService;

    public SemestersController(ISemesterService semesterService)
    {
        _semesterService = semesterService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] SemesterQueryRequestModel query)
    {
        var result = await _semesterService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<SemesterResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<SemesterResponseModel>>> GetById(Guid id)
    {
        var semester = await _semesterService.GetByIdAsync(id);
        if (semester is null)
            return NotFound(ApiResponse<SemesterResponseModel>.Fail("Semester not found"));

        return Ok(ApiResponse<SemesterResponseModel>.Ok(semester.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SemesterResponseModel>>> Create([FromBody] CreateSemesterRequestModel request)
    {
        try
        {
            var created = await _semesterService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<SemesterResponseModel>.Ok(created.ToResponseModel(), "Semester created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.SemesterId }, response);
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<SemesterResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<SemesterResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateSemesterRequestModel request)
    {
        try
        {
            var updated = await _semesterService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Semester not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Semester updated successfully"));
        }
        catch (InvalidRequestException ex)
        {
            return BadRequest(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/start")]
    public async Task<ActionResult<ApiResponse<object?>>> Start(Guid id)
    {
        var started = await _semesterService.StartAsync(id);
        if (!started)
            return NotFound(ApiResponse<object?>.Fail("Semester not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Semester started successfully"));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/close")]
    public async Task<ActionResult<ApiResponse<object?>>> Close(Guid id)
    {
        var closed = await _semesterService.CloseAsync(id);
        if (!closed)
            return NotFound(ApiResponse<object?>.Fail("Semester not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Semester closed successfully"));
    }
}
