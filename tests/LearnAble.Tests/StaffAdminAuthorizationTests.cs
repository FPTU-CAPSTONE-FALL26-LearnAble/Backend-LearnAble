using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class StaffAdminAuthorizationTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<AppUser> CreateActor(UserRole role, Guid? universityId = null)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var user = new AppUser
        {
            UniversityId = universityId ?? await db.Universities.Select(u => u.UniversityId).FirstAsync(),
            Role = role,
            Email = $"{Guid.NewGuid():N}@example.com",
            UserCode = Guid.NewGuid().ToString("N")[..16],
            FullName = "Authorization test",
            Status = UserStatus.Active
        };
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser actor, object? body = null)
    {
        var tokens = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests",
            Audience = "AudioTests",
            AccessTokenExpiryMinutes = 60
        }));
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            tokens.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return _client.SendAsync(request);
    }

    private static object NewAccount(UserRole role, Guid universityId) => new
    {
        universityId,
        role = role.ToString(),
        email = $"{Guid.NewGuid():N}@example.com",
        userCode = Guid.NewGuid().ToString("N")[..16],
        fullName = "New account",
        password = "Test-password-123!"
    };

    [Theory]
    [InlineData(UserRole.Student, HttpStatusCode.Created)]
    [InlineData(UserRole.Lecturer, HttpStatusCode.Created)]
    [InlineData(UserRole.Examiner, HttpStatusCode.Created)]
    [InlineData(UserRole.Staff, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Admin, HttpStatusCode.Forbidden)]
    public async Task Staff_Creates_Only_School_Business_Accounts(UserRole role, HttpStatusCode expected)
    {
        var staff = await CreateActor(UserRole.Staff);
        using var response = await Send(HttpMethod.Post, "/users", staff, NewAccount(role, staff.UniversityId!.Value));
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Staff_Cannot_Read_Or_Create_Users_In_Another_School()
    {
        var staff = await CreateActor(UserRole.Staff);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var foreignUniversity = await db.Universities.Where(u => u.UniversityId != staff.UniversityId).FirstAsync();
        var student = await CreateActor(UserRole.Student, foreignUniversity.UniversityId);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/users/{student.UserId}", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/users", staff,
            NewAccount(UserRole.Student, foreignUniversity.UniversityId))).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Staff, HttpStatusCode.Created)]
    [InlineData(UserRole.Admin, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Student, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Lecturer, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Examiner, HttpStatusCode.Forbidden)]
    public async Task Admin_Provisions_Only_Staff(UserRole role, HttpStatusCode expected)
    {
        var admin = await CreateActor(UserRole.Admin);
        using var response = await Send(HttpMethod.Post, "/users", admin, NewAccount(role, admin.UniversityId!.Value));
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Staff_Updates_Own_School_Information_But_Cannot_Deactivate_It()
    {
        var staff = await CreateActor(UserRole.Staff);
        var body = new { name = "School", shortName = "S", nameEn = "School", address = "New address" };
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/universities/{staff.UniversityId}", staff, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Patch, $"/universities/{staff.UniversityId}/deactivate", staff)).StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var foreign = await db.Universities.FirstAsync(u => u.UniversityId != staff.UniversityId);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"/universities/{foreign.UniversityId}", staff, body)).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Staff)]
    public async Task Administrative_Roles_Cannot_Author_Exams_Or_Questions(UserRole role)
    {
        var actor = await CreateActor(role);
        foreach (var path in new[] { "/examsubjects", "/exampapers/00000000-0000-0000-0000-000000000001/versions", "/examschedules", "/examshifts", "/questions" })
        {
            var response = await Send(HttpMethod.Post, path, actor, new { });
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{path}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Admin_Has_No_Academic_Data_Scope_And_User_List_Contains_Only_Staff()
    {
        var admin = await CreateActor(UserRole.Admin);
        var staff = await CreateActor(UserRole.Staff, admin.UniversityId);
        await CreateActor(UserRole.Student, admin.UniversityId);
        using var departments = await Send(HttpMethod.Get, "/departments", admin);
        Assert.Equal(HttpStatusCode.OK, departments.StatusCode);
        var departmentBody = await departments.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(departmentBody.GetProperty("data").GetProperty("items").EnumerateArray());
        using var users = await Send(HttpMethod.Get, "/users?pageSize=100", admin);
        Assert.Equal(HttpStatusCode.OK, users.StatusCode);
        var userBody = await users.Content.ReadFromJsonAsync<JsonElement>();
        var items = userBody.GetProperty("data").GetProperty("items").EnumerateArray().ToArray();
        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Equal("Staff", item.GetProperty("role").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/users/{admin.UserId}", admin)).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Staff, HttpStatusCode.Created)]
    [InlineData(UserRole.Admin, HttpStatusCode.Forbidden)]
    public async Task School_Configuration_Is_Staff_Responsibility(UserRole role, HttpStatusCode expected)
    {
        var actor = await CreateActor(role);
        var department = new
        {
            universityId = actor.UniversityId,
            departmentCode = Guid.NewGuid().ToString("N")[..12],
            departmentName = "Configured by school staff"
        };
        Assert.Equal(expected, (await Send(HttpMethod.Post, "/departments", actor, department)).StatusCode);
        var room = new
        {
            universityId = actor.UniversityId,
            roomCode = Guid.NewGuid().ToString("N")[..12],
            name = "Configured exam room",
            isActive = true
        };
        Assert.Equal(expected, (await Send(HttpMethod.Post, "/examrooms", actor, room)).StatusCode);
    }

    [Fact]
    public async Task Legacy_Admin_Token_Is_Rejected_Even_When_Account_Remains_Admin()
    {
        var admin = await CreateActor(UserRole.Admin);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, admin.UserId.ToString()),
            new Claim(ClaimTypes.Role, "Admin"),
            new Claim("university_id", admin.UniversityId.ToString()),
            new Claim("is_super_admin", "true")
        };
        var token = new JwtSecurityToken("AudioTests", "AudioTests", claims, expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AudioApiFactory.Secret)), SecurityAlgorithms.HmacSha256));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(request)).StatusCode);
    }
}
