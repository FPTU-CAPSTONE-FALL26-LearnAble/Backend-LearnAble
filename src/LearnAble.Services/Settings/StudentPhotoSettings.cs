namespace LearnAble.BE.Services.Settings;

public sealed class StudentPhotoSettings
{
    public string BucketName { get; set; } = "";
    public string KeyPrefix { get; set; } = "imgs/students";
    public const int MaximumZipBytes = 50 * 1024 * 1024;
    public const int MaximumRequestBytes = MaximumZipBytes + 6 * 1024 * 1024;
    public const int MaximumExpandedBytes = 200 * 1024 * 1024;
}
