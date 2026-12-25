using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FaceSignInController(IFaceSignInService service, IAuthService auth) : ControllerBase
{
    [AllowAnonymous, HttpPost("auth/face/match"), EnableRateLimiting("face-auth")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    // The entire accepted request fits in memory: ASP.NET must not spill biometric frames to temporary files.
    [RequestFormLimits(MemoryBufferThreshold = 2 * 1024 * 1024, MultipartBodyLengthLimit = 300 * 1024,
        MultipartHeadersLengthLimit = 4096, ValueCountLimit = 5)]
    public async Task<IActionResult> Match([FromForm] FaceMatchRequestModel request, CancellationToken ct)
    {
        if (!service.Available) throw FaceSignInException.Unavailable();
        if (request.Frames.Count is < 3 or > 5 || request.Frames.Any(f => f.Length is < 1 or > 300 * 1024))
            throw new FaceSignInException("FACE_NOT_CLEAR", 422, "Provide 3 to 5 JPEG frames, at most 300 KB each.");
        var frames = new List<byte[]>();
        try
        {
            foreach (var file in request.Frames)
            {
                using var data = new MemoryStream();
                await file.CopyToAsync(data, ct); frames.Add(data.ToArray());
            }
            var match = await service.MatchAsync(frames, ClientIp, ct);
            return Ok(ApiResponse<FaceMatchResponseModel>.Ok(new(match.Ticket, match.ExpiresAt, match.DisplayName, match.UniversityName, match.UserCode), "Face matched"));
        }
        finally { foreach (var bytes in frames) System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes); }
    }

    [AllowAnonymous, HttpPost("auth/face/confirm"), EnableRateLimiting("face-auth")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Confirm(FaceConfirmRequestModel request, CancellationToken ct)
    {
        var result = await auth.ConfirmFaceAsync(request.Ticket, ClientIp, ct);
        if (result is null) throw FaceSignInException.InvalidTicket();
        return Ok(ApiResponse<AuthResponseModel>.Ok(result.ToResponseModel(), "Login successful"));
    }

    [Authorize(Roles = "Student"), HttpGet("me/face-sign-in")]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var status = await service.GetStatusAsync(ct);
        return Ok(ApiResponse<FaceSignInStatusResponseModel>.Ok(new(status.Enabled, status.PolicyVersion, status.PhotoStatus)));
    }

    [Authorize(Roles = "Student"), HttpPut("me/face-sign-in"), EnableRateLimiting("face-consent")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> SetConsent(FaceConsentRequestModel request, CancellationToken ct)
    {
        var status = await service.SetConsentAsync(request.Enabled, request.PolicyVersion, ct);
        return Ok(ApiResponse<FaceSignInStatusResponseModel>.Ok(new(status.Enabled, status.PolicyVersion, status.PhotoStatus)));
    }
    private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
