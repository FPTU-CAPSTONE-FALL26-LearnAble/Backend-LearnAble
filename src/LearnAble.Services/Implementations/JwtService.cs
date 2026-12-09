using LearnAble.BE.Repositories.Tenancy;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LearnAble.BE.Services.Implementations;

public class JwtService : IJwtService
{
    private readonly JwtSettings _jwtSettings;

    public JwtService(IOptions<JwtSettings> jwtSettings)
    {
        _jwtSettings = jwtSettings.Value;
    }

    public string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid? universityId)
        => GenerateAccessToken(userId, fullName, email, role, universityId, 0, false);

    public string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid? universityId, long securityVersion, bool mustChangePassword)
        => GenerateAccessToken(userId, fullName, email, role, universityId, securityVersion, mustChangePassword, null);

    public string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid? universityId, long securityVersion, bool mustChangePassword, Guid? sessionId)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, fullName),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role),
            new Claim("security_version", securityVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim("must_change_password", mustChangePassword ? "true" : "false"),
            new Claim(UniversityPrivileges.AccessVersionClaim, UniversityPrivileges.AccessVersion),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (universityId.HasValue) claims.Add(new Claim("university_id", universityId.Value.ToString()));

        if (sessionId.HasValue) claims.Add(new Claim("session_id", sessionId.Value.ToString()));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpiryMinutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }
}
