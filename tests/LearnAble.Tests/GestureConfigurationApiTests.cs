using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class GestureConfigurationApiTests : IDisposable
{
    private readonly AudioApiFactory _factory;
    private readonly bool _ownsFactory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    internal readonly RoomOperationClock Clock = new();
    internal const string Base = "/gesture-configurations";

    private sealed class TestCatalog : IGestureCatalog
    {
        // Fixtures only: these are not desktop capability declarations.
        public IReadOnlyList<GestureCodeDto> Gestures { get; } = [new("TEST_G1", "Test gesture 1"), new("TEST_G2", "Test gesture 2")];
        public IReadOnlyList<GestureCodeDto> Actions { get; } = [new("TEST_A1", "Test action 1"), new("TEST_A2", "Test action 2")];
    }

    public GestureConfigurationApiTests() : this(new AudioApiFactory(), true) { }
    internal GestureConfigurationApiTests(AudioApiFactory factory) : this(factory, false) { }
    private GestureConfigurationApiTests(AudioApiFactory factory, bool ownsFactory)
    {
        _factory = factory;
        _ownsFactory = ownsFactory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IGestureCatalog>();
            services.AddSingleton<IGestureCatalog, TestCatalog>();
        }));
        _client = _application.CreateClient();
    }

    internal async Task<AppUser> Actor(UserRole role = UserRole.Admin, Guid? universityId = null)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var school = universityId ?? await db.Universities.Select(school => school.UniversityId).FirstAsync();
        var user = new AppUser { UniversityId = school, Role = role, UserCode = Guid.NewGuid().ToString("N")[..15],
            Email = $"{Guid.NewGuid():N}@example.com", FullName = "Gesture " + role };
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser actor, object? body = null, string? tag = null, HttpClient? client = null)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        var message = new HttpRequestMessage(method, "/api/v1" + path);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (body is not null) message.Content = JsonContent.Create(body);
        if (tag is not null) message.Headers.TryAddWithoutValidation("If-Match", tag);
        return (client ?? _client).SendAsync(message);
    }

    internal static Task<JsonElement> Data(HttpResponseMessage response) => ExamGradingApiTests.Data(response);
    internal static string Tag(HttpResponseMessage response) => response.Headers.ETag!.Tag;
    internal static object Request(bool enabled = false, int hold = 500, object[]? bindings = null) => new
    {
        isEnabled = enabled, preferredHand = "Either", confidenceThreshold = 0.85m,
        holdDurationMs = hold, cooldownMs = 1000, requireRelease = true, bindings = bindings ?? []
    };
    internal async Task<(JsonElement Data, string Tag)> Current(AppUser actor)
    {
        var response = await Send(HttpMethod.Get, Base + "/current", actor);
        return (await Data(response), Tag(response));
    }

    [Fact]
    public async Task Versions_Are_Immutable_Audited_And_Same_Content_Does_Not_Create_A_Version()
    {
        var admin = await Actor();
        var before = await Current(admin);
        var version = before.Data.GetProperty("version").GetInt64();
        var body = Request(true, bindings: [new { gestureCode = " test_g2 ", actionCode = "test_a1", isEnabled = true },
            new { gestureCode = "TEST_G1", actionCode = "TEST_A1", isEnabled = true }]);
        var saved = await Send(HttpMethod.Put, Base + "/current", admin, body, before.Tag);
        var after = await Data(saved);
        Assert.Equal(version + 1, after.GetProperty("version").GetInt64());
        Assert.Equal("TEST_G1", after.GetProperty("bindings")[0].GetProperty("gestureCode").GetString());
        var repeat = await Send(HttpMethod.Put, Base + "/current", admin, body, Tag(saved));
        var repeated = await Data(repeat);
        Assert.Equal(after.GetProperty("settingId").GetGuid(), repeated.GetProperty("settingId").GetGuid());
        Assert.Equal(after.GetProperty("version").GetInt64(), repeated.GetProperty("version").GetInt64());
        Assert.Equal(after.GetProperty("confidenceThreshold").GetDecimal(), repeated.GetProperty("confidenceThreshold").GetDecimal());
        Assert.Equal(Tag(saved), Tag(repeat));
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, Base + "/current", admin, Request(hold: 501), before.Tag)).StatusCode);
        var old = await Data(await Send(HttpMethod.Get, Base + "/" + version, admin));
        Assert.Equal(before.Data.ToString(), old.ToString());
        var history = await Data(await Send(HttpMethod.Get, Base + "?page=1&pageSize=1", admin));
        Assert.Equal(version + 1, history.GetProperty("items")[0].GetProperty("version").GetInt64());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.EntityId == after.GetProperty("settingId").GetGuid() && a.Action == "UpdateGestureConfiguration"));
        Assert.Equal(2, await db.GestureBindings.CountAsync(binding => binding.SettingId == after.GetProperty("settingId").GetGuid()));
    }

    [Fact]
    public async Task Runtime_Read_Is_Shared_Across_Schools_But_Only_Admin_Can_Write_Or_View_History()
    {
        var admin = await Actor();
        var current = await Current(admin);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreign = await db.Universities.Where(school => school.UniversityId != admin.UniversityId).Select(school => school.UniversityId).FirstAsync();
        foreach (var role in new[] { UserRole.Student, UserRole.Lecturer, UserRole.Examiner, UserRole.Staff })
        {
            var actor = await Actor(role, foreign);
            var shared = await Current(actor);
            Assert.Equal(current.Tag, shared.Tag);
            Assert.False(shared.Data.TryGetProperty("updatedBy", out _));
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, Base + "/catalog", actor)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, Base + "/" + current.Data.GetProperty("version").GetInt64(), actor)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, Base, actor)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, Base + "/edit-status", actor)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, Base + "/current", actor, Request(hold: 501), current.Tag)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1" + Base + "/current")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_Unsupported_Codes_Invalid_Parameters_And_Missing_ETags_Do_Not_Write()
    {
        var admin = await Actor();
        var before = await Current(admin);
        var bodies = new object[]
        {
            Request(true, bindings: [new { gestureCode = "TEST_G1", actionCode = "TEST_A1", isEnabled = true }, new { gestureCode = "test_g1", actionCode = "TEST_A2", isEnabled = false }]),
            Request(bindings: [new { gestureCode = "UNKNOWN", actionCode = "TEST_A1", isEnabled = false }]),
            Request(bindings: [new { gestureCode = "TEST_G1", actionCode = "UNKNOWN", isEnabled = false }]),
            Request(true), Request(hold: -1), Request(hold: 10001),
            new { isEnabled = false, preferredHand = "Both", confidenceThreshold = 0.85m, holdDurationMs = 500, cooldownMs = 1000, requireRelease = true, bindings = Array.Empty<object>() },
            new { isEnabled = false, preferredHand = "Either", confidenceThreshold = 0.12345m, holdDurationMs = 500, cooldownMs = 1000, requireRelease = true, bindings = Array.Empty<object>() },
            new { isEnabled = false, preferredHand = "Either", confidenceThreshold = 0.85m, holdDurationMs = 500, cooldownMs = 60001, requireRelease = true, bindings = Array.Empty<object>() },
            new { isEnabled = false, preferredHand = "Either", confidenceThreshold = 0.85m, holdDurationMs = 500, cooldownMs = 1000, requireRelease = true, bindings = Array.Empty<object>(), version = 999 },
            new { isEnabled = false }
        };
        foreach (var body in bodies)
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, Base + "/current", admin, body, before.Tag)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, Base + "/current", admin, Request())).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, Base + "/current", admin, Request(), "garbage")).StatusCode);
        Assert.Equal(before.Tag, (await Current(admin)).Tag);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, Base + "/999999", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Get, Base + "?page=0", admin)).StatusCode);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 10000, 60000)]
    public async Task Parameter_Boundaries_And_Hand_Normalization_Are_Accepted(decimal confidence, int hold, int cooldown)
    {
        var admin = await Actor();
        var current = await Current(admin);
        var result = await Data(await Send(HttpMethod.Put, Base + "/current", admin, new
        {
            isEnabled = false, preferredHand = " right ", confidenceThreshold = confidence,
            holdDurationMs = hold, cooldownMs = cooldown, requireRelease = false, bindings = Array.Empty<object>()
        }, current.Tag));
        Assert.Equal("Right", result.GetProperty("preferredHand").GetString());
        Assert.Equal(confidence, result.GetProperty("confidenceThreshold").GetDecimal());
    }

    [Fact]
    public async Task Production_Catalog_Rejects_Test_Only_Codes_And_Does_Not_Auto_Enable_Settings()
    {
        var admin = await Actor();
        using var productionClient = _factory.CreateClient();
        var before = await Current(admin);
        var catalog = await Data(await Send(HttpMethod.Get, Base + "/catalog", admin, client: productionClient));
        Assert.Equal(9, catalog.GetProperty("gestures").GetArrayLength());
        Assert.Equal(9, catalog.GetProperty("actions").GetArrayLength());
        var response = await Send(HttpMethod.Get, Base + "/current", admin, client: productionClient);
        Assert.False((await Data(response)).GetProperty("isEnabled").GetBoolean());
        Assert.Equal(before.Tag, Tag(response));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, Base + "/current", admin,
            Request(true, bindings: [new { gestureCode = "TEST_G1", actionCode = "TEST_A1", isEnabled = true }]), Tag(response), productionClient)).StatusCode);
        Assert.Equal(before.Tag, (await Current(admin)).Tag);
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
        if (_ownsFactory) _factory.Dispose();
    }
}
