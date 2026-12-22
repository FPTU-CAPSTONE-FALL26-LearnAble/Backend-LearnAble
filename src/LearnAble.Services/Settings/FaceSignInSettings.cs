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
    public bool IsValid() => double.IsFinite(Threshold) && Threshold is > 0 and <= 1 &&
        double.IsFinite(Margin) && Margin is > 0 and <= 1 && TicketSeconds is >= 10 and <= 60 &&
        CandidateLeadMinutes is >= 0 and <= 120 && PolicyVersion > 0 && RetentionDays is >= 1 and <= 90 &&
        ModelVersion.Length is > 0 and <= 100;
}
