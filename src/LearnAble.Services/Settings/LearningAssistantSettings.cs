namespace LearnAble.BE.Services.Settings;

public sealed class LearningAssistantSettings
{
    public int IndexingChunkCharacters { get; set; } = 1200;
    public int IndexingChunkOverlap { get; set; } = 150;
    public int IndexingMaxChunks { get; set; } = 256;
    public int IndexingTimeoutSeconds { get; set; } = 180;
    public bool RealtimeEnabled { get; set; }
    public string RealtimeModel { get; set; } = string.Empty;
    public string RealtimeVoice { get; set; } = "marin";
    public double RealtimeVadThreshold { get; set; } = 0.4;
    public int RealtimePrefixPaddingMs { get; set; } = 500;
    public int RealtimeSilenceDurationMs { get; set; } = 250;
    public bool SpeechEnabled { get; set; }
    public string SpeechCacheVersion { get; set; } = "1";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4.1-mini";
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
    public int EmbeddingDimensions { get; set; } = 1536;
    public bool WebEnabled { get; set; }
    public string WebModel { get; set; } = "gpt-5.4-mini";
    public string[] TrustedDomains { get; set; } = Array.Empty<string>();
    public int TopK { get; set; } = 5;
    public int MaxCandidateChunks { get; set; } = 1000;
    public double MinimumSimilarity { get; set; } = 0.55;
    public int MinimumEvidenceChunks { get; set; } = 1;
    public int MaxOutputTokens { get; set; } = 1200;
    public int MaxDailyTurns { get; set; } = 1000;
    public bool DisableRateLimits { get; set; }
    public int HistoryMessages { get; set; } = 8;
    public int TimeoutSeconds { get; set; } = 45;
    public bool RetentionCleanupEnabled { get; set; }
    public int RetentionDays { get; set; } = 90;
}

