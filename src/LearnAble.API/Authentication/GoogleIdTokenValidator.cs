using System.IdentityModel.Tokens.Jwt;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace LearnAble.BE.API.Authentication;

public sealed class GoogleIdTokenValidator(IOptions<GoogleAuthSettings> settings,
    IConfigurationManager<OpenIdConnectConfiguration>? discovery = null) : IGoogleIdTokenValidator
{
    private readonly IConfigurationManager<OpenIdConnectConfiguration> _discovery = discovery ?? new ConfigurationManager<OpenIdConnectConfiguration>(
        "https://accounts.google.com/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever());

    public async Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct)
    {
        OpenIdConnectConfiguration configuration;
        try
        {
            configuration = await _discovery.GetConfigurationAsync(ct);
        }
        catch (InvalidOperationException) when (!ct.IsCancellationRequested)
        {
            throw new ServiceStorageException("Google sign-in is temporarily unavailable.");
        }
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var parameters = new TokenValidationParameters
        {
            ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
            ValidAudience = settings.Value.ClientId,
            IssuerSigningKeys = configuration.SigningKeys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidateIssuer = true,
            ValidateAudience = true,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        try
        {
            var principal = handler.ValidateToken(idToken, parameters, out _);
            var subject = principal.FindFirst("sub")?.Value;
            var nonce = principal.FindFirst("nonce")?.Value;
            var presenter = principal.FindFirst("azp")?.Value;
            return subject is { Length: > 0 and <= 255 } && nonce is { Length: 64 } &&
                (presenter is null || presenter == settings.Value.ClientId)
                ? new GoogleIdentity(subject, nonce) : null;
        }
        catch (SecurityTokenSignatureKeyNotFoundException)
        {
            _discovery.RequestRefresh();
            return null;
        }
        catch (Exception exception) when (exception is SecurityTokenException or ArgumentException)
        {
            return null;
        }
    }
}
