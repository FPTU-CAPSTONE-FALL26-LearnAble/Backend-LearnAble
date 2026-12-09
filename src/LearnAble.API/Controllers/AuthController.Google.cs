using System.Security.Claims;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers;

public partial class AuthController
{
    private const string LoginNonceCookie = "__Host-learnable-google-login";
    private const string LinkNonceCookie = "__Host-learnable-google-link";

    [AllowAnonymous]
    [EnableRateLimiting("google-auth")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("google/challenge")]
    public Task<IActionResult> GoogleChallenge(CancellationToken ct) => GoogleChallengeAsync(null, LoginNonceCookie, ct);

    [Authorize]
    [EnableRateLimiting("google-auth")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("google/link/challenge")]
    public async Task<IActionResult> GoogleLinkChallenge(CancellationToken ct)
    {
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? await GoogleChallengeAsync(userId, LinkNonceCookie, ct)
            : Unauthorized(ApiResponse<object?>.Fail("Invalid session."));
    }

    [AllowAnonymous]
    [EnableRateLimiting("google-auth")]
    [RequestSizeLimit(32 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin(GoogleLoginRequestModel request, CancellationToken ct)
    {
        if (!_authService.GoogleEnabled)
        {
            return GoogleUnavailable();
        }

        var nonce = TakeGoogleNonce(LoginNonceCookie);
        var result = await _authService.GoogleLoginAsync(request.IdToken, nonce, ct);
        return result is null
            ? Unauthorized(ApiResponse<AuthResponseModel>.Fail("Google sign-in failed."))
            : Ok(ApiResponse<AuthResponseModel>.Ok(result.ToResponseModel(), "Login successful"));
    }

    [Authorize]
    [EnableRateLimiting("google-auth")]
    [RequestSizeLimit(32 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("google/link")]
    public async Task<IActionResult> LinkGoogle(LinkGoogleRequestModel request, CancellationToken ct)
    {
        if (!_authService.GoogleEnabled)
        {
            return GoogleUnavailable();
        }

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized(ApiResponse<object?>.Fail("Invalid session."));
        }

        Guid? universityId = Guid.TryParse(User.FindFirstValue("university_id"), out var parsedUniversityId)
            ? parsedUniversityId : null;
        _ = long.TryParse(User.FindFirstValue("security_version"), out var securityVersion);
        var linked = await _authService.LinkGoogleAsync(userId, universityId, securityVersion, request.Password,
            request.IdToken, TakeGoogleNonce(LinkNonceCookie), ct);
        return linked
            ? Ok(ApiResponse<object?>.Ok(null, "Google account linked."))
            : BadRequest(ApiResponse<object?>.Fail("Google account could not be linked."));
    }

    private async Task<IActionResult> GoogleChallengeAsync(Guid? userId, string cookie, CancellationToken ct)
    {
        if (!_authService.GoogleEnabled)
        {
            return GoogleUnavailable();
        }

        var nonce = await _authService.CreateGoogleChallengeAsync(userId, ct);
        var options = GoogleCookieOptions();
        options.MaxAge = TimeSpan.FromMinutes(5);
        Response.Cookies.Append(cookie, nonce, options);
        return Ok(ApiResponse<GoogleChallengeResponseModel>.Ok(new GoogleChallengeResponseModel(nonce)));
    }

    private string TakeGoogleNonce(string cookie)
    {
        Request.Cookies.TryGetValue(cookie, out var nonce);
        Response.Cookies.Delete(cookie, GoogleCookieOptions());
        return nonce ?? string.Empty;
    }

    private static CookieOptions GoogleCookieOptions() =>
        new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/" };

    private ObjectResult GoogleUnavailable() =>
        StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object?>.Fail("Google sign-in is unavailable."));
}
