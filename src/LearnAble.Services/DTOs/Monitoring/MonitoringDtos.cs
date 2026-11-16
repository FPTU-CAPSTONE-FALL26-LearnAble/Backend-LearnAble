namespace LearnAble.BE.Services.DTOs;

public sealed record RequestMetricsDto(int WindowSeconds, long Requests, long ServerErrors, double ErrorRatePercent, double AverageDurationMs);
public sealed record MonitoringAlertDto(string Code, string Severity, string Message);
public sealed record MonitoringDto(DateTimeOffset Timestamp, string Status, string DatabaseStatus, double UptimeSeconds,
    long WorkingSetBytes, RequestMetricsDto Metrics, IReadOnlyList<MonitoringAlertDto> Alerts);
