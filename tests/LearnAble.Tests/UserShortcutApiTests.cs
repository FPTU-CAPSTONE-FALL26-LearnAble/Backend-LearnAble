using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class UserShortcutApiTests : IClassFixture<AudioApiFactory>, IDisposable
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;
    private const string BasePath = "/api/v1/me/shortcuts";

    public UserShortcutApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<AppUser> ActorAsync(UserRole role = UserRole.Student, Guid? universityId = null)
    {
        await using var database = new LearnAbleDbContext(_factory.DatabaseOptions);
        var actor = new AppUser
        {
            UniversityId = universityId ?? await database.Universities.Select(university => university.UniversityId).FirstAsync(),
            Role = role,
            FullName = "Shortcut owner",
            Email = $"{Guid.NewGuid():N}@example.com",
            UserCode = Guid.NewGuid().ToString("N")[..12]
        };
        database.Add(actor);
        await database.SaveChangesAsync();
        return actor;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser? actor, object? body = null, string? tag = null)
    {
        using var request = new HttpRequestMessage(method, BasePath + path);
        if (actor is not null)
        {
            var jwt = new JwtService(Options.Create(new JwtSettings
            {
                Secret = AudioApiFactory.Secret,
                Issuer = "AudioTests",
                Audience = "AudioTests",
                AccessTokenExpiryMinutes = 60
            }));
            var token = jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        if (tag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", tag);
        }
        return await _client.SendAsync(request);
    }

    private static object Request(string action = "NEXT_QUESTION", string key = "Alt+KeyN", bool enabled = true)
    {
        return new { actionCode = action, keyCombination = key, isEnabled = enabled };
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Lecturer)]
    [InlineData(UserRole.Examiner)]
    [InlineData(UserRole.Staff)]
    [InlineData(UserRole.Admin)]
    public async Task EveryActiveRoleCanManageOnlyItsOwnShortcuts(UserRole role)
    {
        var actor = await ActorAsync(role);
        Assert.Empty((await DataAsync(await SendAsync(HttpMethod.Get, "", actor))).EnumerateArray());
        var createdResponse = await SendAsync(HttpMethod.Post, "", actor, Request(key: "keyn+alt+shift"));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = await DataAsync(createdResponse);
        var shortcutId = created.GetProperty("shortcutId").GetGuid();
        var tag = createdResponse.Headers.ETag!.ToString();
        Assert.Equal("Alt+Shift+KeyN", created.GetProperty("keyCombination").GetString());
        Assert.Equal(tag, created.GetProperty("eTag").GetString());
        Assert.EndsWith($"/me/shortcuts/{shortcutId}", createdResponse.Headers.Location!.ToString(), StringComparison.Ordinal);
        var path = $"/{shortcutId}";
        var detail = await DataAsync(await SendAsync(HttpMethod.Get, path, actor));
        Assert.Equal(shortcutId, detail.GetProperty("shortcutId").GetGuid());
        var list = await DataAsync(await SendAsync(HttpMethod.Get, "", actor));
        Assert.Single(list.EnumerateArray());
        Assert.Equal(tag, list[0].GetProperty("eTag").GetString());

        var unchanged = await SendAsync(HttpMethod.Put, path, actor, Request(key: "shift+alt+keyn"), tag);
        await DataAsync(unchanged);
        Assert.Equal(tag, unchanged.Headers.ETag!.ToString());
        var updatedResponse = await SendAsync(HttpMethod.Put, path, actor, Request(key: "Alt+KeyP", enabled: false), tag);
        var updated = await DataAsync(updatedResponse);
        Assert.False(updated.GetProperty("isEnabled").GetBoolean());
        var nextTag = updatedResponse.Headers.ETag!.ToString();
        Assert.NotEqual(tag, nextTag);
        Assert.Equal(HttpStatusCode.PreconditionFailed,
            (await SendAsync(HttpMethod.Put, path, actor, Request(), tag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(HttpMethod.Delete, path, actor, tag: tag)).StatusCode);
        await DataAsync(await SendAsync(HttpMethod.Delete, path, actor, tag: nextTag));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, actor)).StatusCode);
        Assert.Empty((await DataAsync(await SendAsync(HttpMethod.Get, "", actor))).EnumerateArray());
    }

    [Fact]
    public async Task OwnershipIsEnforcedAcrossUsersSchoolsAndSystemAdmin()
    {
        var owner = await ActorAsync();
        var sameSchool = await ActorAsync();
        await using var database = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreignUniversity = await database.Universities.Where(university => university.UniversityId != owner.UniversityId)
            .Select(university => university.UniversityId).FirstAsync();
        var foreignOwner = await ActorAsync(universityId: foreignUniversity);
        var admin = await ActorAsync(UserRole.Admin);
        var response = await SendAsync(HttpMethod.Post, "", owner, Request());
        var created = await DataAsync(response);
        var path = "/" + created.GetProperty("shortcutId").GetGuid();
        foreach (var other in new[] { sameSchool, foreignOwner, admin })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, other)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await SendAsync(HttpMethod.Put, path, other, Request(), response.Headers.ETag!.ToString())).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await SendAsync(HttpMethod.Delete, path, other, tag: response.Headers.ETag!.ToString())).StatusCode);
            Assert.Empty((await DataAsync(await SendAsync(HttpMethod.Get, "", other))).EnumerateArray());
            await DataAsync(await SendAsync(HttpMethod.Post, "", other, Request()));
        }
        Assert.Single((await DataAsync(await SendAsync(HttpMethod.Get, "", owner))).EnumerateArray());
    }

    [Fact]
    public async Task DuplicateActionsAndCanonicalCombinationsConflictIncludingDisabledRows()
    {
        var actor = await ActorAsync();
        await DataAsync(await SendAsync(HttpMethod.Post, "", actor, Request(key: "Alt+Shift+KeyN", enabled: false)));
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(HttpMethod.Post, "", actor, Request(action: "PREVIOUS_QUESTION", key: "shift+keyn+alt"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(HttpMethod.Post, "", actor, Request(key: "Alt+KeyP"))).StatusCode);
        var secondResponse = await SendAsync(HttpMethod.Post, "", actor, Request(action: "PREVIOUS_QUESTION", key: "Alt+KeyP"));
        var second = await DataAsync(secondResponse);
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(HttpMethod.Put, "/" + second.GetProperty("shortcutId").GetGuid(), actor,
                Request(action: "PREVIOUS_QUESTION", key: "Alt+Shift+KeyN"), secondResponse.Headers.ETag!.ToString())).StatusCode);
    }

    [Fact]
    public async Task AuthenticationValidationAndPreconditionsAreRequired()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "", null)).StatusCode);
        var actor = await ActorAsync();
        var invalidRequests = new object[]
        {
            Request(action: "UNKNOWN_ACTION"),
            Request(key: "KeyN"),
            Request(key: "Ctrl+KeyW"),
            Request(key: "Alt+Alt+KeyN"),
            Request(key: new string('A', 65)),
            new { actionCode = "NEXT_QUESTION", keyCombination = "Alt+KeyN" },
            new { actionCode = "NEXT_QUESTION", keyCombination = "Alt+KeyN", isEnabled = true, userId = Guid.NewGuid() }
        };
        foreach (var body in invalidRequests)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "", actor, body)).StatusCode);
        }
        var created = await DataAsync(await SendAsync(HttpMethod.Post, "", actor, Request()));
        var path = "/" + created.GetProperty("shortcutId").GetGuid();
        Assert.Equal((HttpStatusCode)428, (await SendAsync(HttpMethod.Put, path, actor, Request())).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await SendAsync(HttpMethod.Delete, path, actor)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed,
            (await SendAsync(HttpMethod.Delete, path, actor, tag: UserShortcutETagHelper.Create(Guid.NewGuid(), Guid.NewGuid()))).StatusCode);
        var catalog = await DataAsync(await SendAsync(HttpMethod.Get, "/catalog", actor));
        Assert.Contains(catalog.GetProperty("actions").EnumerateArray(), action => action.GetProperty("code").GetString() == "NEXT_QUESTION");
        await using var database = new LearnAbleDbContext(_factory.DatabaseOptions);
        (await database.AppUsers.SingleAsync(user => user.UserId == actor.UserId)).Status = UserStatus.Inactive;
        await database.SaveChangesAsync();
        var blocked = await SendAsync(HttpMethod.Get, "", actor);
        Assert.True(blocked.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}
