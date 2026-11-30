using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using LearnAble.BE.API.Authentication;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class GoogleIdTokenValidatorTests
{
    private const string Issuer = "https://accounts.google.com";
    private const string ClientId = "test.apps.googleusercontent.com";

    [Theory]
    [InlineData(Issuer, ClientId, false, false, true)]
    [InlineData(Issuer, "other.apps.googleusercontent.com", false, false, false)]
    [InlineData("https://other.example", ClientId, false, false, false)]
    [InlineData(Issuer, ClientId, true, false, false)]
    [InlineData(Issuer, ClientId, false, true, false)]
    public async Task ValidatesIssuerAudienceExpiryAndSignature(string issuer, string audience, bool expired,
        bool wrongKey, bool accepted)
    {
        using var trusted = RSA.Create(2048);
        using var untrusted = RSA.Create(2048);
        var configuration = new OpenIdConnectConfiguration();
        configuration.SigningKeys.Add(new RsaSecurityKey(trusted));
        var validator = new GoogleIdTokenValidator(Options.Create(new GoogleAuthSettings { ClientId = ClientId }),
            new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration));
        var nonce = new string('A', 64);
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(issuer, audience, [new Claim("sub", "subject"), new Claim("nonce", nonce)],
            now.AddMinutes(-30), expired ? now.AddMinutes(-10) : now.AddMinutes(5),
            new SigningCredentials(new RsaSecurityKey(wrongKey ? untrusted : trusted), SecurityAlgorithms.RsaSha256));

        var result = await validator.ValidateAsync(new JwtSecurityTokenHandler().WriteToken(token), default);

        if (accepted)
        {
            Assert.NotNull(result);
            Assert.Equal("subject", result.Subject);
            Assert.Equal(nonce, result.Nonce);
        }
        else
        {
            Assert.Null(result);
        }
    }
}
