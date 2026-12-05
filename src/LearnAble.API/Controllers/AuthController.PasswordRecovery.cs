using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Implementations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers;

public partial class AuthController
{
    [AllowAnonymous, HttpPost("forgot-password"), EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequestModel request, [FromServices] PasswordRecoveryService recovery, CancellationToken ct)
    {
        await recovery.RequestAsync(request.Email, ct);
        return Accepted(ApiResponse<object?>.Ok(null, "If the account is eligible, a new password will be sent to its email address."));
    }
}
