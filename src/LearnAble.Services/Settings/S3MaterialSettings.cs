namespace LearnAble.BE.Services.Settings;

public sealed class S3MaterialSettings
{
    public string BucketName { get; set; } = "learnanble";
    public string KeyPrefix { get; set; } = "material";
}
