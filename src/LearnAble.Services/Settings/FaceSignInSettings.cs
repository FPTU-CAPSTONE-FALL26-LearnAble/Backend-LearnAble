namespace LearnAble.BE.Services.Settings;

public sealed class FaceSignInSettings
{
    public bool Enabled { get; set; }
    public bool AllowUnverifiedLivenessInDevelopment { get; set; }
    public double Threshold { get; set; } = 0.45;
    public double Margin { get; set; } = 0.10;
    public int TicketSeconds { get; set; } = 60;
    public int CandidateLeadMinutes { get; set; } = 60;
    public int PolicyVersion { get; set; } = 1;
    public int RetentionDays { get; set; } = 30;
    public string ModelVersion { get; set; } = "yunet2023mar-sface2021dec-v1";
    public string DetectionModelPath { get; set; } = "";
    public string RecognitionModelPath { get; set; } = "";
    public FaceWebSettings Web { get; set; } = new();
    public string LivenessModelPath { get; set; } = "";
    public string LivenessModelVersion { get; set; } = "minifasnetv2-2.7-80x80-v1";
    public double? LivenessThreshold { get; set; }
    public bool LivenessCalibrationApproved { get; set; }
    public bool IsValid() => double.IsFinite(Threshold) && Threshold is > 0 and <= 1 &&
        double.IsFinite(Margin) && Margin is > 0 and <= 1 && TicketSeconds is >= 10 and <= 60 &&
        CandidateLeadMinutes is >= 0 and <= 120 && PolicyVersion > 0 && RetentionDays is >= 1 and <= 90 &&
        ModelVersion.Length is > 0 and <= 100 && Web.IsValid() && LivenessModelVersion.Length is > 0 and <= 100 &&
        (LivenessThreshold is null || double.IsFinite(LivenessThreshold.Value) && LivenessThreshold is > 0 and <= 1);
}

public sealed class FaceWebSettings
{
    public bool Enabled { get; set; }
    // No uncalibrated defaults for the all-student candidate pool.
    public double? Threshold { get; set; }
    public double? Margin { get; set; }
    public int RequestsPerMinute { get; set; } = 60;
    public int QueueLimit { get; set; } = 10;
    public bool IsValid() => RequestsPerMinute is >= 1 and <= 1000 && QueueLimit is >= 0 and <= 30 &&
        (!Enabled || Threshold is > 0 and <= 1 && double.IsFinite(Threshold.Value) &&
            Margin is > 0 and <= 1 && double.IsFinite(Margin.Value));
}
