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
public partial class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IAccountManagementService _accounts;
    private readonly ICurrentUserService _currentUser;
    public AuthController(IAuthService authService, IAccountManagementService accounts, ICurrentUserService currentUser)
    {
        _authService = authService;
        _accounts = accounts;
        _currentUser = currentUser;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("password-login")]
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
    [LearnAble.BE.API.Middleware.AllowPasswordChange]
    [HttpGet("me")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ApiResponse<CurrentUserResponseModel>>> Me(CancellationToken ct)
    {
        var current = await _currentUser.GetAsync(ct);
        if (current is null)
        {
            return Unauthorized(ApiResponse<CurrentUserResponseModel>.Fail("Invalid token"));
        }

        return Ok(ApiResponse<CurrentUserResponseModel>.Ok(current.ToResponseModel()));
    }
    [Authorize]
    [LearnAble.BE.API.Middleware.AllowPasswordChange]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequestModel request, CancellationToken ct)
    {
        await _accounts.ChangePasswordAsync(request.ToServiceDto(), ct);
        return Ok(ApiResponse<object?>.Ok(null, "Password changed. Sign in again."));
    }
}
