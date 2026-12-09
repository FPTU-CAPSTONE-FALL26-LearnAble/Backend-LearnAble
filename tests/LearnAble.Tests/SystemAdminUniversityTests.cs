using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class SystemAdminUniversityTests
{
    [Fact]
    public async Task AdminWithoutUniversityCanLoginRefreshAndManageUniversities()
    {
        using var factory = new AudioApiFactory();
        using var client = factory.CreateClient();
        var password = "System-admin-test-123!";
        var admin = new AppUser
        {
            UniversityId = null,
            Role = UserRole.Admin,
            UserCode = Guid.NewGuid().ToString("N")[..16],
            Email = $"{Guid.NewGuid():N}@example.invalid",
            FullName = "System administrator",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
        };
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            db.AppUsers.Add(admin);
            await db.SaveChangesAsync();
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = admin.UserCode, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var signedIn = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, signedIn.GetProperty("universityId").ValueKind);
        var accessToken = signedIn.GetProperty("accessToken").GetString()!;
        Assert.DoesNotContain(new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims,
            claim => claim.Type == "university_id");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var profile = (await me.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("universityId").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("university").ValueKind);

        using var universities = await client.GetAsync("/api/v1/universities");
        Assert.Equal(HttpStatusCode.OK, universities.StatusCode);
        List<Guid> schoolIds;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            schoolIds = await db.Universities.Select(school => school.UniversityId).Take(2).ToListAsync();
        }
        Assert.Equal(2, schoolIds.Count);
        foreach (var schoolId in schoolIds)
        {
            using var created = await client.PostAsJsonAsync("/api/v1/users", new
            {
                universityId = schoolId,
                role = "Staff",
                userCode = Guid.NewGuid().ToString("N")[..16],
                email = $"{Guid.NewGuid():N}@example.invalid",
                fullName = "School staff"
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new { refreshToken = signedIn.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var refreshed = (await refresh.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, refreshed.GetProperty("universityId").ValueKind);

        using var recovery = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = admin.Email });
        Assert.Equal(HttpStatusCode.Accepted, recovery.StatusCode);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.True(await db.Set<CredentialEmail>().AnyAsync(email => email.UserId == admin.UserId && email.Kind == "PasswordRecovery"));
        }
    }

    [Fact]
    public async Task StaffWithoutUniversityCannotLogin()
    {
        using var factory = new AudioApiFactory();
        using var client = factory.CreateClient();
        var password = "No-university-test-123!";
        var staff = new AppUser
        {
            UniversityId = null,
            Role = UserRole.Staff,
            UserCode = Guid.NewGuid().ToString("N")[..16],
            Email = $"{Guid.NewGuid():N}@example.invalid",
            FullName = "Orphan staff",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
        };
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            db.AppUsers.Add(staff);
            await db.SaveChangesAsync();
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = staff.UserCode, password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }
}
