namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record RequestMetricsResponseModel(int WindowSeconds, long Requests, long ServerErrors, double ErrorRatePercent, double AverageDurationMs);
public sealed record MonitoringAlertResponseModel(string Code, string Severity, string Message);
public sealed record MonitoringResponseModel(DateTimeOffset Timestamp, string Status, string DatabaseStatus, double UptimeSeconds,
    long WorkingSetBytes, RequestMetricsResponseModel Metrics, IReadOnlyList<MonitoringAlertResponseModel> Alerts);
