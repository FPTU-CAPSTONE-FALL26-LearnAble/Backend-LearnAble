namespace LearnAble.BE.Services.Settings;

public sealed class LocalTtsSettings
{
    public string ModelId { get; set; } = "vieneu-learnable";
    public string ModelVersion { get; set; } = "ngoc-huyen-kaggle-20261108";
    public string VoiceId { get; set; } = "learnable_vi";
    public int LeaseSeconds { get; set; } = 180;
    public int MaxAttempts { get; set; } = 3;
    public bool AllowSmokeModel { get; set; }
}
