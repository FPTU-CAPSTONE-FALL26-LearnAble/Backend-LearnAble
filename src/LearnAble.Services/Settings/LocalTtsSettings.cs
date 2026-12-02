namespace LearnAble.BE.Services.Settings;

public sealed class LocalTtsSettings
{
    public string ModelId { get; set; } = "vieneu-learnable";
    public string ModelVersion { get; set; } = "ngoc-huyen-kaggle-20261108";
    public string VoiceId { get; set; } = "learnable_vi";
    public int LeaseSeconds { get; set; } = 180;
    public int MaxAttempts { get; set; } = 3;
    public bool AllowSmokeModel { get; set; }
    public List<LocalTtsVoiceSettings> QuestionVoices { get; set; } = new();

    public bool HasValidQuestionVoices() => QuestionVoices is not null && QuestionVoices.All(v => v is not null &&
        v.Language is "vi" or "en" && !string.IsNullOrWhiteSpace(v.VoiceId) && v.VoiceId.Length <= 100 &&
        !string.IsNullOrWhiteSpace(v.ModelId) && v.ModelId.Length <= 100 &&
        !string.IsNullOrWhiteSpace(v.ModelVersion) && v.ModelVersion.Length <= 100) &&
        QuestionVoices.Select(v => (v.Language, v.VoiceId)).Distinct().Count() == QuestionVoices.Count &&
        !QuestionVoices.Any(v => v.Language == "vi" && v.VoiceId == VoiceId);
}

public sealed class LocalTtsVoiceSettings
{
    public string Language { get; set; } = "";
    public string VoiceId { get; set; } = "";
    public string ModelId { get; set; } = "";
    public string ModelVersion { get; set; } = "";
}
