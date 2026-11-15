namespace LearnAble.BE.Services.Settings;

public sealed class ExamActivitySettings
{
    public const string SectionName = "ExamActivities";
    public bool Enabled { get; set; }
    public string PolicyVersion { get; set; } = "activity-policy-v1";
    public int RetentionDays { get; set; } = 30;
    public int UploadGraceSeconds { get; set; } = 600;

    public bool IsValid()
    {
        return !Enabled || (!string.IsNullOrWhiteSpace(PolicyVersion) && PolicyVersion.Length <= 100 &&
            RetentionDays is >= 1 and <= 3650 && UploadGraceSeconds is >= 60 and <= 3600);
    }
}
