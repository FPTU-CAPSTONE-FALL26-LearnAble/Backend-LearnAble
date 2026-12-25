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

[ApiController, ApiVersion("1.0"), AllowAnonymous]
[Route("api/v{version:apiVersion}/auth/face/web")]
[EnableRateLimiting("face-web-auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WebFaceSignInController(IFaceSignInService service, IAuthService auth) : ControllerBase
{
    [HttpPost("match"), RequestSizeLimit(2 * 1024 * 1024)]
    [RequestFormLimits(MemoryBufferThreshold = 2 * 1024 * 1024, MultipartBodyLengthLimit = 300 * 1024,
        MultipartHeadersLengthLimit = 4096, ValueCountLimit = 5)]
    public async Task<IActionResult> Match([FromForm] FaceMatchRequestModel request, CancellationToken ct)
    {
        if (!service.WebAvailable) throw FaceSignInException.Unavailable();
        if (request.Frames.Count is < 3 or > 5 || request.Frames.Any(f => f.Length is < 1 or > 300 * 1024))
            throw new FaceSignInException("FACE_NOT_CLEAR", 422, "Provide 3 to 5 JPEG frames, at most 300 KB each.");
        var frames = new List<byte[]>();
        try
        {
            foreach (var file in request.Frames)
            {
                using var data = new MemoryStream(); await file.CopyToAsync(data, ct); frames.Add(data.ToArray());
            }
            var match = await service.MatchWebAsync(frames, ClientIp, ct);
            return Ok(ApiResponse<FaceMatchResponseModel>.Ok(new(match.Ticket, match.ExpiresAt, match.DisplayName, match.UniversityName, match.UserCode), "Face matched"));
        }
        finally { foreach (var frame in frames) System.Security.Cryptography.CryptographicOperations.ZeroMemory(frame); }
    }

    [HttpPost("confirm"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Confirm(FaceConfirmRequestModel request, CancellationToken ct)
    {
        var result = await auth.ConfirmWebFaceAsync(request.Ticket, ClientIp, ct);
        if (result is null) throw FaceSignInException.InvalidTicket();
        return Ok(ApiResponse<AuthResponseModel>.Ok(result.ToResponseModel(), "Login successful"));
    }
    private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
