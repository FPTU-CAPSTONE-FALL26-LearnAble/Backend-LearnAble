namespace LearnAble.BE.Services.Settings;

/// <summary>Configuration section "Tts" for the external VieNeu-TTS FastAPI service.</summary>
public sealed class TtsSettings
{
    public const string SectionName = "Tts";

    /// <summary>Starts the background worker. Questions are queued as Pending even when disabled.</summary>
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Sent as X-API-Key. Supply it through the Tts__ApiKey environment variable, never appsettings.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Optional voice id; null or empty uses the service default.</summary>
    public string? Voice { get; set; }

    /// <summary>Per-request synthesis timeout. CPU hosts can need minutes for one segment.</summary>
    public int TimeoutSeconds { get; set; } = 300;
    public int HealthTimeoutSeconds { get; set; } = 10;
    public int MaxAttempts { get; set; } = 5;
    public int BatchSize { get; set; } = 5;
    public int PollIntervalSeconds { get; set; } = 15;

    /// <summary>Delay after the service is down, overloaded (503) or rejects the API key.</summary>
    public int UnavailableDelaySeconds { get; set; } = 60;

    /// <summary>First retry delay after a failed attempt; doubles per attempt up to MaxRetryDelaySeconds.</summary>
    public int RetryBaseDelaySeconds { get; set; } = 30;
    public int MaxRetryDelaySeconds { get; set; } = 1800;

    /// <summary>Extra time beyond TimeoutSeconds before a Processing segment from a crashed worker is reclaimed.</summary>
    public int LeaseMarginSeconds { get; set; } = 120;

    public TimeSpan ProcessingLease => TimeSpan.FromSeconds(TimeoutSeconds + LeaseMarginSeconds);

    public bool IsValid()
    {
        if (!Enabled)
        {
            return true;
        }

        return Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            TimeoutSeconds is >= 1 and <= 3600 && HealthTimeoutSeconds is >= 1 and <= 120 && MaxAttempts is >= 1 and <= 100 &&
            BatchSize is >= 1 and <= 100 && PollIntervalSeconds is >= 1 and <= 3600 && UnavailableDelaySeconds is >= 1 and <= 3600 &&
            RetryBaseDelaySeconds is >= 1 and <= 86400 && MaxRetryDelaySeconds >= RetryBaseDelaySeconds && MaxRetryDelaySeconds <= 86400 &&
            LeaseMarginSeconds is >= 0 and <= 3600;
    }
}
