using System.Diagnostics;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Monitoring;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class MonitoringService(IDatabaseHealthProbe database, RequestMetrics metrics, TimeProvider clock,
    IOptions<MonitoringSettings> settings) : IMonitoringService
{
    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            return await database.CanConnectAsync(timeout.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task<MonitoringDto> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        var ready = await IsReadyAsync(cancellationToken);
        var snapshot = metrics.Snapshot();
        var alerts = new List<MonitoringAlertDto>();
        if (!ready)
        {
            alerts.Add(new("database_unavailable", "critical", "Database connectivity check failed."));
        }
        if (snapshot.Requests >= settings.Value.MinimumRequests)
        {
            if (snapshot.ErrorRatePercent >= settings.Value.ErrorRatePercent)
            {
                alerts.Add(new("high_error_rate", "warning", "HTTP server error rate exceeded the configured threshold."));
            }
            if (snapshot.AverageDurationMs >= settings.Value.AverageDurationMs)
            {
                alerts.Add(new("high_latency", "warning", "Average HTTP duration exceeded the configured threshold."));
            }
        }
        using var process = Process.GetCurrentProcess();
        return new(clock.GetUtcNow(), !ready ? "unhealthy" : alerts.Count > 0 ? "degraded" : "healthy",
            ready ? "healthy" : "unhealthy", metrics.UptimeSeconds, process.WorkingSet64, snapshot, alerts);
    }
}
