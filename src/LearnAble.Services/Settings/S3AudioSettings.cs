namespace LearnAble.BE.Services.Settings;

public sealed class S3AudioSettings
{
    public string BucketName { get; set; } = "learnanble";
    public string Region { get; set; } = "ap-southeast-2";
    public string KeyPrefix { get; set; } = "audio";
}
