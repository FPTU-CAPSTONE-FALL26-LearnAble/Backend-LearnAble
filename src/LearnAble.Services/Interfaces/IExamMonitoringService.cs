using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;

public interface IExamMonitoringService
{
    Task<MonitoringHeartbeatResult> HeartbeatAsync(Guid attemptId, MonitoringHeartbeat request, CancellationToken cancellationToken);
    Task<ExamMonitoringDto> GetAsync(Guid scheduleId, CancellationToken cancellationToken);
}
