using LearnAble.BE.Repositories.Tenancy;
using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponseModel>>> Login([FromBody] LoginRequestModel request)
    {
        var result = await _authService.LoginAsync(request.ToServiceDto());
        if (result is null)
        {
            return Unauthorized(ApiResponse<AuthResponseModel>.Fail("Invalid email or password"));
        }

        return Ok(ApiResponse<AuthResponseModel>.Ok(result.ToResponseModel(), "Login successful"));
    }

    [AllowAnonymous]
    [HttpPost("refresh-token")]
    public async Task<ActionResult<ApiResponse<AuthResponseModel>>> RefreshToken([FromBody] RefreshTokenRequestModel request)
    {
        var result = await _authService.RefreshTokenAsync(request.ToServiceDto());
        if (result is null)
        {
            return Unauthorized(ApiResponse<AuthResponseModel>.Fail("Invalid or expired refresh token"));
        }

        return Ok(ApiResponse<AuthResponseModel>.Ok(result.ToResponseModel(), "Token refreshed successfully"));
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<ActionResult<ApiResponse<object?>>> Logout([FromBody] LogoutRequestModel request)
    {
        var success = await _authService.LogoutAsync(request.ToServiceDto());
        if (!success)
        {
            return NotFound(ApiResponse<object?>.Fail("Refresh token not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Logout successful"));
    }

    [Authorize]
    [HttpGet("me")]
    public ActionResult<ApiResponse<CurrentUserResponseModel>> Me()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(ApiResponse<CurrentUserResponseModel>.Fail("Invalid token"));
        }

        var response = new CurrentUserResponseModel
        {
            UniversityId = Guid.TryParse(User.FindFirstValue("university_id"), out var universityId) ? universityId : Guid.Empty,
            IsSuperAdmin = UniversityPrivileges.IsSystemAdministrator(User),
            UserId = userId,
            FullName = User.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
            Email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
            Role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty
        };
        return Ok(ApiResponse<CurrentUserResponseModel>.Ok(response));
    }
}
