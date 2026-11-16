namespace LearnAble.BE.Services.Settings;

public sealed class ExamSignalSettings
{
    public bool Enabled { get; set; } = true;
    public int LossThresholdSeconds { get; set; } = 90;
    public int PollIntervalSeconds { get; set; } = 15;
}
