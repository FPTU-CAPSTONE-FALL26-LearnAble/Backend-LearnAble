namespace LearnAble.BE.Services.Settings;

public sealed class ProctoringSettings
{
    public const string SectionName = "Proctoring";
    public bool Enabled { get; set; }
    public string PolicyVersion { get; set; } = "recording-policy-v1";
    public int DefaultRetentionDays { get; set; } = 30;
    public int UploadGraceSeconds { get; set; } = 600;
    public int SegmentDurationSeconds { get; set; } = 60;
    public int UploadJitterMaxSeconds { get; set; } = 15;
    public int UploadUrlLifetimeSeconds { get; set; } = 300;
    public int PlaybackUrlLifetimeSeconds { get; set; } = 300;
    public int MaxSegmentDurationSeconds { get; set; } = 70;
    public long MaxSegmentSizeBytes { get; set; } = 10 * 1024 * 1024;
    public long MaxAttemptSizeBytes { get; set; } = 2L * 1024 * 1024 * 1024;
    public int MaxSegmentsPerRecording { get; set; } = 2000;
    public int MaxRecordingsPerAttempt { get; set; } = 10;
    public string FfprobePath { get; set; } = "ffprobe";
    public int ProbeTimeoutSeconds { get; set; } = 15;

    public bool IsValid()
    {
        return !Enabled || (!string.IsNullOrWhiteSpace(PolicyVersion) && PolicyVersion.Length <= 100 &&
            DefaultRetentionDays is >= 1 and <= 3650 && UploadGraceSeconds is >= 60 and <= 3600 &&
            SegmentDurationSeconds is >= 10 and <= 120 && MaxSegmentDurationSeconds >= SegmentDurationSeconds && MaxSegmentDurationSeconds <= 180 &&
            UploadJitterMaxSeconds is >= 0 and <= 60 && UploadUrlLifetimeSeconds is >= 30 and <= 900 &&
            PlaybackUrlLifetimeSeconds is >= 30 and <= 900 && MaxSegmentSizeBytes is > 0 and <= 100 * 1024 * 1024 &&
            MaxAttemptSizeBytes >= MaxSegmentSizeBytes && MaxSegmentsPerRecording is >= 1 and <= 10000 &&
            MaxRecordingsPerAttempt is >= 1 and <= 20 && ProbeTimeoutSeconds is >= 1 and <= 60 && !string.IsNullOrWhiteSpace(FfprobePath));
    }
}
