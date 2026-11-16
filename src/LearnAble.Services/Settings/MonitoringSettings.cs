namespace LearnAble.BE.Services.Settings;

public sealed class MonitoringSettings
{
    public int MinimumRequests { get; set; } = 20;
    public double ErrorRatePercent { get; set; } = 5;
    public double AverageDurationMs { get; set; } = 1000;
}
