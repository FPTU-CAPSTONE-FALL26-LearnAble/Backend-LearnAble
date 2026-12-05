using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using Asp.Versioning;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[Authorize(Roles = "Staff,Admin")]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IAccountManagementService _accounts;

    public UsersController(IUserService userService, IAccountManagementService accounts)
    {
        _userService = userService;
        _accounts = accounts;
    }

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
        var shapedItems = mapped.Items.Select(item => FieldSelector.Select(item, requestedFields)).ToList();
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
        {
            return NotFound(ApiResponse<UserResponseModel>.Fail("User not found"));
        }

        Response.Headers.ETag = StaffManagementETagHelper.Create(user.UserId, user.Revision);
        return Ok(ApiResponse<UserResponseModel>.Ok(user.ToResponseModel()));
    }

    [Authorize(Roles = "Staff,Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserResponseModel>>> Create([FromBody] CreateUserRequestModel request)
    {
        var created = await _userService.CreateAsync(request.ToServiceDto());
        var response = ApiResponse<UserResponseModel>.Ok(created.ToResponseModel(), "User created successfully");
        return CreatedAtAction(nameof(GetById), new { id = created.UserId }, response);
    }

    [Authorize(Roles = "Staff,Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateUserRequestModel request)
    {
        var updated = await _userService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
        {
            return NotFound(ApiResponse<object?>.Fail("User not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "User updated successfully"));
    }

    [Authorize(Roles = "Staff,Admin")]
    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        await _accounts.DeactivateAsync(id, HttpContext.RequestAborted);

        return Ok(ApiResponse<object?>.Ok(null, "User deactivated successfully"));
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _accounts.ActivateAsync(id, StaffManagementETagHelper.Parse(ifMatch, id), ct);
        return AccountResponse(result, "User activated successfully");
    }

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _accounts.ResetPasswordAsync(id, request.ToServiceDto(), StaffManagementETagHelper.Parse(ifMatch, id), ct);
        return AccountResponse(result, "Password reset. The new password will be emailed to the user.");
    }

    [Authorize(Roles = "Staff")]
    [HttpPatch("{id:guid}/role")]
    public async Task<IActionResult> CorrectRole(Guid id, CorrectUserRoleRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _accounts.CorrectRoleAsync(id, request.ToServiceDto(), StaffManagementETagHelper.Parse(ifMatch, id), ct);
        return AccountResponse(result, "User role corrected successfully");
    }

    private IActionResult AccountResponse(LearnAble.BE.Services.DTOs.AccountStateDto result, string message)
    {
        Response.Headers.ETag = StaffManagementETagHelper.Create(result.UserId, result.Revision);
        return Ok(ApiResponse<AccountStateResponseModel>.Ok(result.ToResponseModel(), message));
    }

    [HttpGet("{id:guid}/credentials/delivery")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CredentialDelivery(Guid id, [FromServices] LearnAble.BE.Services.Implementations.CredentialEmailManagementService mail, CancellationToken ct) =>
        Ok(ApiResponse<CredentialDeliveryResponseModel?>.Ok((await mail.GetAsync(id, false, ct)).ToResponseModel()));

    [HttpPost("{id:guid}/credentials/resend")]
    public async Task<IActionResult> ResendCredentials(Guid id, [FromServices] LearnAble.BE.Services.Implementations.CredentialEmailManagementService mail, CancellationToken ct) =>
        Accepted(ApiResponse<CredentialDeliveryResponseModel?>.Ok((await mail.GetAsync(id, true, ct)).ToResponseModel(), "Credential email queued."));
}
