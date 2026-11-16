using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using LearnAble.BE.API.Realtime;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamRoomOperationTests
{
    private sealed class RoomPeer(WebSocket socket) : IDisposable
    {
        private string _pending = "";
        public void Dispose() => socket.Dispose();
        public async Task SendAsync(object message)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + '\u001e');
            await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        public async Task<JsonElement> NextAsync(int milliseconds = 5000)
        {
            using var timeout = new CancellationTokenSource(milliseconds);
            var bytes = new byte[8192];
            while (true)
            {
                var boundary = _pending.IndexOf('\u001e');
                if (boundary >= 0)
                {
                    var frame = _pending[..boundary];
                    _pending = _pending[(boundary + 1)..];
                    var json = JsonDocument.Parse(frame).RootElement.Clone();
                    if (json.TryGetProperty("type", out var type) && type.GetInt32() == 6)
                    {
                        continue;
                    }
                    return json;
                }
                var received = await socket.ReceiveAsync(bytes.AsMemory(), timeout.Token);
                Assert.NotEqual(WebSocketMessageType.Close, received.MessageType);
                _pending += Encoding.UTF8.GetString(bytes, 0, received.Count);
            }
        }
        public async Task SubscribeAsync(Guid scheduleId, bool allowed = true)
        {
            await SendAsync(new { type = 1, invocationId = "subscribe", target = "SubscribeSchedule", arguments = new[] { scheduleId } });
            var reply = await NextAsync();
            Assert.Equal(3, reply.GetProperty("type").GetInt32());
            Assert.Equal(!allowed, reply.TryGetProperty("error", out _));
        }
    }

    private static string RoomToken(AppUser user)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        return jwt.GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
    }

    private async Task<RoomPeer> ConnectRoomAsync(AppUser user)
    {
        var token = RoomToken(user);
        var socket = await _application.Server.CreateWebSocketClient().ConnectAsync(
            new Uri("ws://localhost/hubs/exam-rooms?access_token=" + Uri.EscapeDataString(token)), CancellationToken.None);
        var peer = new RoomPeer(socket);
        await peer.SendAsync(new { protocol = "json", version = 1 });
        Assert.False((await peer.NextAsync()).TryGetProperty("error", out _));
        return peer;
    }

    [Fact]
    public async Task RealtimeBroadcastsToBothInvigilatorsAndRemovesRevokedAssignments()
    {
        var scenario = await SetupAsync();
        using var chief = await ConnectRoomAsync(scenario.Chief);
        using var assistant = await ConnectRoomAsync(scenario.Assistant);
        using var outsider = await ConnectRoomAsync(scenario.Outsider);
        await chief.SubscribeAsync(scenario.ScheduleId);
        await assistant.SubscribeAsync(scenario.ScheduleId);
        await outsider.SubscribeAsync(scenario.ScheduleId, false);
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(scenario, "check-in"), scenario.Chief));
        foreach (var peer in new[] { chief, assistant })
        {
            var message = await peer.NextAsync();
            Assert.Equal("ExamRoomChanged", message.GetProperty("target").GetString());
            var payload = message.GetProperty("arguments")[0];
            Assert.Equal(scenario.ScheduleId, payload.GetProperty("scheduleId").GetGuid());
            Assert.Equal("AttendanceChanged", payload.GetProperty("changeType").GetString());
            Assert.Equal(4, payload.EnumerateObject().Count());
        }
        await using (var database = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var assignment = await database.InvigilatorAssignments.SingleAsync(item => item.ExamScheduleId == scenario.ScheduleId && item.LecturerId == scenario.Assistant.UserId);
            assignment.Status = InvigilatorAssignmentStatus.Cancelled;
            await database.SaveChangesAsync();
        }
        _application.Services.GetRequiredService<IExamRoomChangePublisher>().Publish(scenario.ScheduleId, ExamRoomChangeKind.AttendanceChanged);
        await chief.NextAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => assistant.NextAsync(500));
        Assert.Single(_application.Services.GetRequiredService<ExamRoomSubscriptions>().ForSchedule(scenario.ScheduleId));
    }

    [Fact]
    public async Task RealtimeAutomaticAbsencePublishesAfterFinalization()
    {
        var scenario = await SetupAsync();
        await using (var database = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var schedule = await database.ExamSchedules.FindAsync(scenario.ScheduleId);
            schedule!.AttendancePolicyVersion = 1;
            await database.SaveChangesAsync();
        }
        using var chief = await ConnectRoomAsync(scenario.Chief);
        await chief.SubscribeAsync(scenario.ScheduleId);
        _clock.Now = scenario.Start.AddHours(2);
        await using (var scope = _application.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IExamAttendanceFinalizationService>().FinalizeAsync(scenario.ScheduleId, default);
        }
        var message = await chief.NextAsync();
        Assert.Equal("AttendanceFinalized", message.GetProperty("arguments")[0].GetProperty("changeType").GetString());
        await using var verification = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        Assert.True((await verification.ExamSchedules.FindAsync(scenario.ScheduleId))!.AttendanceFinalizedAt.HasValue);
        Assert.True(await verification.StudentExamSheets.AnyAsync(sheet => sheet.EnrollmentId == scenario.EnrollmentId && sheet.AbsenceRecordedAutomatically));
    }

    [Fact]
    public async Task RealtimeCorsRequiresExplicitOriginAndQueryTokensStayOnHub()
    {
        var scenario = await SetupAsync();
        using var application = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Realtime:AllowedOrigins:0"] = "https://exam.example" })));
        using var client = application.CreateClient();
        async Task<HttpResponseMessage> Preflight(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/hubs/exam-rooms/negotiate?negotiateVersion=1");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            return await client.SendAsync(request);
        }
        var allowed = await Preflight("https://exam.example");
        Assert.Equal("https://exam.example", Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Credentials")));
        var rejected = await Preflight("https://other.example");
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        Assert.False(rejected.Headers.Contains("Access-Control-Allow-Origin"));
        var upgrade = application.Server.CreateWebSocketClient();
        upgrade.ConfigureRequest = request => request.Headers.Add("Origin", "https://other.example");
        await Assert.ThrowsAsync<InvalidOperationException>(() => upgrade.ConnectAsync(
            new Uri("ws://localhost/hubs/exam-rooms?access_token=" + Uri.EscapeDataString(RoomToken(scenario.Chief))), CancellationToken.None));
        var queryToken = await _client.GetAsync($"/api/v1/lecturer/exam-schedules/{scenario.ScheduleId}/students?access_token={Uri.EscapeDataString(RoomToken(scenario.Chief))}");
        Assert.Equal(HttpStatusCode.Unauthorized, queryToken.StatusCode);
        var student = new HttpRequestMessage(HttpMethod.Post, "/hubs/exam-rooms/negotiate?negotiateVersion=1");
        student.Headers.Authorization = new AuthenticationHeaderValue("Bearer", RoomToken(scenario.Student));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(student)).StatusCode);
    }

    [Fact]
    public async Task RealtimeRoomIsolationUnsubscribeAndRoleChecks()
    {
        var first = await SetupAsync();
        var second = await SetupAsync();
        using var examiner = await ConnectRoomAsync(first.Examiner);
        using var other = await ConnectRoomAsync(second.Examiner);
        await examiner.SubscribeAsync(first.ScheduleId);
        await other.SubscribeAsync(second.ScheduleId);
        await DataAsync(await SendAsync(HttpMethod.Put, AttendancePath(first, "check-in"), first.Chief));
        await examiner.NextAsync();
        await examiner.SendAsync(new { type = 1, invocationId = "unsubscribe", target = "UnsubscribeSchedule", arguments = new[] { first.ScheduleId } });
        Assert.Equal(3, (await examiner.NextAsync()).GetProperty("type").GetInt32());
        Assert.Empty(_application.Services.GetRequiredService<ExamRoomSubscriptions>().ForSchedule(first.ScheduleId));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => other.NextAsync(500));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/hubs/exam-rooms/negotiate?negotiateVersion=1", null)).StatusCode);
    }
}
