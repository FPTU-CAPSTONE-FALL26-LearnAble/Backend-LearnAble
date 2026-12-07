namespace LearnAble.BE.Services.Settings;

public sealed class UserPhotoSettings
{
    public string BucketName { get; set; } = "";
    public string KeyPrefix { get; set; } = "imgs/users";
    public const int MaximumZipBytes = 50 * 1024 * 1024;
    public const int MaximumRequestBytes = 2 * MaximumZipBytes + 1024 * 1024;
    public const int MaximumExpandedBytes = 200 * 1024 * 1024;
}
