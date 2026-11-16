using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class MonitoringModelMapper
{
    public static MonitoringResponseModel ToResponseModel(this MonitoringDto dto) => new(dto.Timestamp, dto.Status,
        dto.DatabaseStatus, dto.UptimeSeconds, dto.WorkingSetBytes,
        new(dto.Metrics.WindowSeconds, dto.Metrics.Requests, dto.Metrics.ServerErrors, dto.Metrics.ErrorRatePercent, dto.Metrics.AverageDurationMs),
        dto.Alerts.Select(alert => new MonitoringAlertResponseModel(alert.Code, alert.Severity, alert.Message)).ToList());
}
