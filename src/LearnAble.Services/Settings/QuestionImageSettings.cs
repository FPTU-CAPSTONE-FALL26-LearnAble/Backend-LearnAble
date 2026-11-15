namespace LearnAble.BE.Services.Settings;

public sealed class QuestionImageSettings
{
    public const int MaxImages = 5;
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxDescriptionLength = 2000;
    public string BucketName { get; set; } = "learnanble";
    public string KeyPrefix { get; set; } = "imgs/questions";
}
