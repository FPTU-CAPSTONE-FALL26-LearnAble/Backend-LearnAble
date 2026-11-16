using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.API.Middleware;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Monitoring;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class MonitoringTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void MetricsExpireAndRemainAccurateUnderConcurrentTraffic()
    {
        var clock = new Clock();
        var metrics = new RequestMetrics(clock);
        Parallel.For(0, 1000, i => metrics.Record(i % 2 == 0 ? 500 : 200, 100));
        var snapshot = metrics.Snapshot();
        Assert.Equal(1000, snapshot.Requests);
        Assert.Equal(500, snapshot.ServerErrors);
        Assert.Equal(50, snapshot.ErrorRatePercent);
        Assert.Equal(100, snapshot.AverageDurationMs);
        clock.Now = clock.Now.AddSeconds(300);
        Assert.Equal(0, metrics.Snapshot().Requests);
        metrics.Record(200, 20);
        Assert.Equal(1, metrics.Snapshot().Requests);
    }

    [Fact]
    public async Task AlertsRespectMinimumSampleAndResolveWhenWindowExpires()
    {
        var clock = new Clock();
        var metrics = new RequestMetrics(clock);
        var probe = new Mock<IDatabaseHealthProbe>();
        probe.Setup(x => x.CanConnectAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var service = new MonitoringService(probe.Object, metrics, clock, Options.Create(new MonitoringSettings { MinimumRequests = 2 }));
        metrics.Record(500, 2000);
        Assert.Empty((await service.GetSnapshotAsync(default)).Alerts);
        metrics.Record(200, 2000);
        var result = await service.GetSnapshotAsync(default);
        Assert.Equal("degraded", result.Status);
        Assert.Contains(result.Alerts, alert => alert.Code == "high_error_rate");
        Assert.Contains(result.Alerts, alert => alert.Code == "high_latency");
        clock.Now = clock.Now.AddMinutes(5);
        Assert.Equal("healthy", (await service.GetSnapshotAsync(default)).Status);
    }

    [Fact]
    public async Task DatabaseFailureIsSanitizedAndCallerCancellationPropagates()
    {
        var clock = new Clock();
        var probe = new Mock<IDatabaseHealthProbe>();
        probe.Setup(x => x.CanConnectAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret database details"));
        var service = new MonitoringService(probe.Object, new RequestMetrics(clock), clock, Options.Create(new MonitoringSettings()));
        var snapshot = await service.GetSnapshotAsync(default);
        Assert.Equal("unhealthy", snapshot.Status);
        Assert.Equal("database_unavailable", Assert.Single(snapshot.Alerts).Code);
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(snapshot));
        probe.Setup(x => x.CanConnectAsync(It.IsAny<CancellationToken>())).Returns<CancellationToken>(ct => Task.FromCanceled<bool>(ct));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.IsReadyAsync(cancellation.Token));
    }

    [Fact]
    public async Task MiddlewareCountsUnhandledErrorsAndExcludesProbes()
    {
        var metrics = new RequestMetrics(TimeProvider.System);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/topics";
        var failing = new RequestMetricsMiddleware(_ => throw new InvalidOperationException());
        await Assert.ThrowsAsync<InvalidOperationException>(() => failing.InvokeAsync(context, metrics));
        Assert.Equal(1, metrics.Snapshot().ServerErrors);
        context.Request.Path = "/health/ready";
        await new RequestMetricsMiddleware(_ => Task.CompletedTask).InvokeAsync(context, metrics);
        context.Request.Path = "/api/v1/monitoring";
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new ControllerActionDescriptor { ControllerName = "Monitoring" }), "Monitoring"));
        await new RequestMetricsMiddleware(_ => Task.CompletedTask).InvokeAsync(context, metrics);
        Assert.Equal(1, metrics.Snapshot().Requests);
    }

    [Fact]
    public async Task EndpointsEnforceSystemAdministrationAndReadinessStatus()
    {
        var probe = new Mock<IDatabaseHealthProbe>();
        probe.Setup(x => x.CanConnectAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        using var baseFactory = new AudioApiFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDatabaseHealthProbe>();
            services.AddSingleton(probe.Object);
        }));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/monitoring")).StatusCode);
        await using var db = new LearnAbleDbContext(baseFactory.DatabaseOptions);
        var student = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Student);
        var staff = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Staff);
        // Sau refactor "separate admin and staff roles": cờ IsSuperAdmin bị bỏ, quyền
        // SystemAdministration = role Admin. Seed không có Admin nên tạo một user Admin.
        var admin = new LearnAble.BE.Repositories.Entities.AppUser { UniversityId = student.UniversityId, Role = UserRole.Admin,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(admin);
        await db.SaveChangesAsync();
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        foreach (var user in new[] { student, staff, admin })
        {
            var isAdmin = user.Role == UserRole.Admin;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(user.UserId,
                user.FullName, user.Email, user.Role.ToString(), user.UniversityId));
            var response = await client.GetAsync("/api/v1/monitoring");
            Assert.Equal(isAdmin ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
            if (isAdmin)
            {
                var body = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.True(body.GetProperty("success").GetBoolean());
                Assert.Equal("unhealthy", body.GetProperty("data").GetProperty("status").GetString());
            }
        }
        probe.Setup(x => x.CanConnectAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }
}
