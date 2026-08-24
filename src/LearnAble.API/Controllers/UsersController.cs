using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LearnAble.BE.Services.Exceptions;
namespace LearnAble.BE.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    // GET /api/users?searchTerm=an&role=Student&sortBy=-createdAt&fields=fullName,email&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] UserQueryRequestModel query)
    {
        var result = await _userService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<UserResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<UserResponseModel>>> GetById(Guid id)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user is null)
            return NotFound(ApiResponse<UserResponseModel>.Fail("User not found"));

        return Ok(ApiResponse<UserResponseModel>.Ok(user.ToResponseModel()));
    }
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserResponseModel>>> Create([FromBody] CreateUserRequestModel request)
    {
        try
        {
            var created = await _userService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<UserResponseModel>.Ok(created.ToResponseModel(), "User created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.UserId }, response);
        }
        catch (DuplicateEmailException ex)
        {
            return Conflict(ApiResponse<UserResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateUserNameException ex)
        {
            return Conflict(ApiResponse<UserResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateUserCodeException ex)
        {
            return Conflict(ApiResponse<UserResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateUserRequestModel request)
    {
        var updated = await _userService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("User not found"));

        return Ok(ApiResponse<object?>.Ok(null, "User updated successfully"));
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _userService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("User not found"));

        return Ok(ApiResponse<object?>.Ok(null, "User deactivated successfully"));
    }
}
