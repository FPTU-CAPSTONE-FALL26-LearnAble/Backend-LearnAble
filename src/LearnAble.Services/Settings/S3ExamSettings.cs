namespace LearnAble.BE.Services.Settings;

public sealed class S3ExamSettings
{
    public string BucketName { get; set; } = "learnanble";
    public string KeyPrefix { get; set; } = "exam";
}
