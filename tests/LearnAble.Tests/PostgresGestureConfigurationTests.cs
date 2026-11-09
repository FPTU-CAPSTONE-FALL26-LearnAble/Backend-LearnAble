using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresGestureFactAttribute : FactAttribute
{
    public PostgresGestureFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LEARNABLE_GESTURE_TEST_CONNECTION")))
            Skip = "Global gesture checks require a separate freshly migrated local learnable_exam_check_* database via LEARNABLE_GESTURE_TEST_CONNECTION.";
    }
}

public sealed class PostgresGestureConfigurationTests
{
    private sealed class FlushGate : SaveChangesInterceptor
    {
        private string? _target;
        private TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Arm(string target)
        {
            _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _target = target;
        }
        public Task Entered() => _entered.Task.WaitAsync(TimeSpan.FromSeconds(20));
        public void Release() => _release.TrySetResult();

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            var target = _target;
            var matches = target == "configuration"
                ? eventData.Context!.ChangeTracker.Entries<GestureSetting>().Any(entry => entry.Entity.Version > 1)
                : target == "opening" && eventData.Context!.ChangeTracker.Entries<ExamSchedule>().Any(entry => entry.Entity.Status == LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Open);
            if (matches && Interlocked.CompareExchange(ref _target, null, target) == target)
            {
                _entered.TrySetResult();
                await _release.Task.WaitAsync(cancellationToken);
            }
            return result;
        }
    }

    private static DbContextOptions<LearnAbleDbContext> Options(params IInterceptor[] interceptors)
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_GESTURE_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Gesture tests require a disposable local learnable_exam_check_* database.");
        var other = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(other))
        {
            var shared = new NpgsqlConnectionStringBuilder(other);
            if (settings.Host == shared.Host && settings.Port == shared.Port && settings.Database == shared.Database)
                throw new InvalidOperationException("Gesture tests require a separate database because Open schedules in ANY school intentionally block writes.");
        }
        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).AddInterceptors(interceptors).Options;
    }

    [PostgresGestureFact]
    public async Task Global_Gesture_Versions_Roll_Back_And_Serialize_With_Admin_Writes_And_Room_Opening()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var gate = new FlushGate();
        var options = Options(failure, gate);
        using var factory = new AudioApiFactory(options);
        using var api = new GestureConfigurationApiTests(factory);
        var admin = await api.Actor();
        var before = await api.Current(admin);
        var version = before.Data.GetProperty("version").GetInt64();
        // This suite owns a fresh DB: unrelated tests deliberately leave Open rooms.
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamSchedules.AnyAsync(schedule => schedule.Status == LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Open));
            Assert.False(await db.ExamAttempts.AnyAsync(attempt => attempt.Status == LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Active));
        }
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Send(HttpMethod.Put, GestureConfigurationApiTests.Base + "/current", admin,
            GestureConfigurationApiTests.Request(hold: 501), before.Tag)).StatusCode);
        Assert.Equal(before.Tag, (await api.Current(admin)).Tag);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(version, await db.GestureSettings.MaxAsync(setting => setting.Version));
            Assert.False(await db.AuditLogs.AnyAsync(audit => audit.EntityType == "GestureConfiguration"));
        }
        var competing = await Task.WhenAll(
            api.Send(HttpMethod.Put, GestureConfigurationApiTests.Base + "/current", admin, GestureConfigurationApiTests.Request(hold: 501), before.Tag),
            api.Send(HttpMethod.Put, GestureConfigurationApiTests.Base + "/current", admin, GestureConfigurationApiTests.Request(hold: 502), before.Tag));
        Assert.Single(competing, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(competing, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        // Verify the confirmed production codes persist as complete versions too.
        await api.Admin_Explicitly_Saves_All_Production_Bindings_Then_Enables_As_Separate_Version();

        // Open wins the scheduling lock: configuration must see Open after waiting.
        var room = await api.PublishedRoom();
        before = await api.Current(admin);
        gate.Arm("opening");
        var opening = api.Open(room);
        await gate.Entered();
        var updating = api.Send(HttpMethod.Put, GestureConfigurationApiTests.Base + "/current", admin,
            GestureConfigurationApiTests.Request(hold: 503), before.Tag);
        gate.Release();
        await GestureConfigurationApiTests.Data(await opening);
        Assert.Equal(HttpStatusCode.Conflict, (await updating).StatusCode);
        api.Clock.Now = room.EndsAt;
        await GestureConfigurationApiTests.Data(await api.Send(HttpMethod.Post, $"/lecturer/exam-schedules/{room.ScheduleId}/close", room.Chief));

        // Configuration wins: it commits before the room opens, then later writes are blocked.
        room = await api.PublishedRoom();
        before = await api.Current(admin);
        gate.Arm("configuration");
        updating = api.Send(HttpMethod.Put, GestureConfigurationApiTests.Base + "/current", admin,
            GestureConfigurationApiTests.Request(hold: 504), before.Tag);
        await gate.Entered();
        opening = api.Open(room);
        gate.Release();
        var saved = await updating;
        var after = await GestureConfigurationApiTests.Data(saved);
        await GestureConfigurationApiTests.Data(await opening);
        Assert.Equal(before.Data.GetProperty("version").GetInt64() + 1, after.GetProperty("version").GetInt64());
        Assert.Equal(HttpStatusCode.Conflict, (await api.Send(HttpMethod.Put, GestureConfigurationApiTests.Base + "/current", admin,
            GestureConfigurationApiTests.Request(hold: 505), GestureConfigurationApiTests.Tag(saved))).StatusCode);
        api.Clock.Now = room.EndsAt;
        await GestureConfigurationApiTests.Data(await api.Send(HttpMethod.Post, $"/lecturer/exam-schedules/{room.ScheduleId}/close", room.Chief));
        await api.Versions_Are_Immutable_Audited_And_Same_Content_Does_Not_Create_A_Version();
        await api.Runtime_Read_Is_Shared_Across_Schools_But_Only_Admin_Can_Write_Or_View_History();
        await api.Open_Room_In_Another_School_Blocks_Even_NoOp_Until_Chief_Closes_It();
    }
}
