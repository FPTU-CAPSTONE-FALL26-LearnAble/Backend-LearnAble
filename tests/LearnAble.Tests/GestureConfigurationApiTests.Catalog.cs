using System.Net;
using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class GestureConfigurationApiTests
{
    internal static readonly (string Gesture, string Action)[] SuggestedMappings =
    [
        ("ONE_FINGER", "TOGGLE_OPTION_A"),
        ("TWO_FINGERS", "TOGGLE_OPTION_B"),
        ("THREE_FINGERS", "TOGGLE_OPTION_C"),
        ("FOUR_FINGERS", "TOGGLE_OPTION_D"),
        ("OPEN_PALM", "READ_FOCUSED_CONTENT"),
        ("CLOSED_FIST", "TOGGLE_AUDIO_PLAYBACK"),
        ("THUMB_UP", "NEXT_ITEM"),
        ("THUMB_DOWN", "PREVIOUS_ITEM"),
        ("PINCH", "ACTIVATE_FOCUSED_ITEM")
    ];

    [Fact]
    public async Task Production_Catalog_Has_Exact_Stable_Codes_With_Descriptions_And_No_Data_Writes()
    {
        var admin = await Actor();
        using var client = _factory.CreateClient();
        var before = await Current(admin);
        var result = await Data(await Send(HttpMethod.Get, Base + "/catalog", admin, client: client));
        var gestures = result.GetProperty("gestures").EnumerateArray().ToList();
        var actions = result.GetProperty("actions").EnumerateArray().ToList();
        Assert.Equal(SuggestedMappings.Select(pair => pair.Gesture).Order(), gestures.Select(item => item.GetProperty("code").GetString()).Order());
        Assert.Equal(SuggestedMappings.Select(pair => pair.Action).Order(), actions.Select(item => item.GetProperty("code").GetString()).Order());
        foreach (var item in gestures.Concat(actions))
        {
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("name").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("description").GetString()));
        }
        Assert.Equal(before.Tag, (await Current(admin)).Tag);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.AuditLogs.AnyAsync(audit => audit.EntityType == "GestureConfiguration"));
        Assert.Equal(1, await db.GestureSettings.CountAsync());
    }

    [Fact]
    public async Task Admin_Explicitly_Saves_All_Production_Bindings_Then_Enables_As_Separate_Version()
    {
        var admin = await Actor();
        using var client = _factory.CreateClient();
        var before = await Current(admin);
        var bindings = SuggestedMappings.Select(pair => (object)new
        {
            gestureCode = pair.Gesture, actionCode = pair.Action, isEnabled = true
        }).ToArray();
        var saved = await Send(HttpMethod.Put, Base + "/current", admin, Request(false, 700, bindings), before.Tag, client);
        var disabled = await Data(saved);
        Assert.False(disabled.GetProperty("isEnabled").GetBoolean());
        Assert.Equal(9, disabled.GetProperty("bindings").GetArrayLength());
        Assert.Equal(before.Data.GetProperty("version").GetInt64() + 1, disabled.GetProperty("version").GetInt64());
        var enabledResponse = await Send(HttpMethod.Put, Base + "/current", admin, Request(true, 700, bindings), Tag(saved), client);
        var enabled = await Data(enabledResponse);
        Assert.True(enabled.GetProperty("isEnabled").GetBoolean());
        Assert.Equal(disabled.GetProperty("version").GetInt64() + 1, enabled.GetProperty("version").GetInt64());
        var old = await Data(await Send(HttpMethod.Get, Base + "/" + disabled.GetProperty("version").GetInt64(), admin, client: client));
        Assert.False(old.GetProperty("isEnabled").GetBoolean());
        var normalized = SuggestedMappings.Reverse().Select(pair => (object)new
        {
            gestureCode = " " + pair.Gesture.ToLowerInvariant() + " ", actionCode = pair.Action.ToLowerInvariant(), isEnabled = true
        }).ToArray();
        var repeat = await Send(HttpMethod.Put, Base + "/current", admin, Request(true, 700, normalized), Tag(enabledResponse), client);
        await Data(repeat);
        Assert.Equal(Tag(enabledResponse), Tag(repeat));
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, Base + "/current", admin,
            Request(true, 700, bindings), before.Tag, client)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(2, await db.AuditLogs.CountAsync(audit => audit.ActorId == admin.UserId && audit.EntityType == "GestureConfiguration"));
        Assert.Equal(1, await db.GestureSettings.CountAsync(setting => setting.Version == 1 && !setting.IsEnabled));
    }

    [Fact]
    public async Task Reading_Updated_Production_Catalog_Never_Rewrites_Existing_Configuration()
    {
        var admin = await Actor();
        var before = await Current(admin);
        // Existing data remains historical even if its codes are outside the new catalog.
        var saved = await Send(HttpMethod.Put, Base + "/current", admin,
            Request(bindings: [new { gestureCode = "TEST_G1", actionCode = "TEST_A1", isEnabled = false }]), before.Tag);
        await Data(saved);
        using var client = _factory.CreateClient();
        await Data(await Send(HttpMethod.Get, Base + "/catalog", admin, client: client));
        var currentResponse = await Send(HttpMethod.Get, Base + "/current", admin, client: client);
        var current = await Data(currentResponse);
        Assert.Equal(Tag(saved), Tag(currentResponse));
        Assert.Equal("TEST_G1", current.GetProperty("bindings")[0].GetProperty("gestureCode").GetString());
        Assert.False(current.GetProperty("isEnabled").GetBoolean());
    }
}
