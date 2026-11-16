using System.Security.Claims;
using System.Text.Encodings.Web;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.API.Authentication;

public sealed class TtsAgentAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, ILocalTtsService service)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "TtsAgent";
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("TtsAgent ", StringComparison.Ordinal)) { return AuthenticateResult.NoResult(); }
        var identity = await service.AuthenticateAsync(header[9..], Context.RequestAborted);
        if (identity is null) { return AuthenticateResult.Fail("Device credential invalid or expired."); }
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, identity.LecturerId.ToString()),
            new Claim("university_id", identity.UniversityId.ToString()),
            new Claim("tts_agent_id", identity.AgentId.ToString()),
            // Only explicitly device-authenticated endpoints accept this identity. Default endpoints remain JWT-only.
            // Persistence must still revalidate the lecturer's actual role/session on every write.
            new Claim(ClaimTypes.Role, "Lecturer"),
            new Claim("security_version", identity.SecurityVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))
        };
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)), SchemeName));
    }
}
