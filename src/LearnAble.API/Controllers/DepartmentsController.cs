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
public class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _departmentService;

    public DepartmentsController(IDepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    // GET /api/v1/departments?searchTerm=soft&isActive=true&sortBy=-createdAt&fields=departmentId,departmentCode&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] DepartmentQueryRequestModel query)
    {
        var result = await _departmentService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<DepartmentResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<DepartmentResponseModel>>> GetById(Guid id)
    {
        var department = await _departmentService.GetByIdAsync(id);
        if (department is null)
            return NotFound(ApiResponse<DepartmentResponseModel>.Fail("Department not found"));

        return Ok(ApiResponse<DepartmentResponseModel>.Ok(department.ToResponseModel()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<DepartmentResponseModel>>> Create([FromBody] CreateDepartmentRequestModel request)
    {
        try
        {
            var created = await _departmentService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<DepartmentResponseModel>.Ok(created.ToResponseModel(), "Department created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.DepartmentId }, response);
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<DepartmentResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateDepartmentRequestModel request)
    {
        var updated = await _departmentService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Department not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Department updated successfully"));
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _departmentService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("Department not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Department deactivated successfully"));
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        var activated = await _departmentService.ActivateAsync(id);
        if (!activated)
            return NotFound(ApiResponse<object?>.Fail("Department not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Department activated successfully"));
    }
}
