using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

/// <summary>
/// Text-to-speech state of one spoken segment: the question itself (OptionId is null) or one answer option.
/// The generated file is published through QuestionAudio/QuestionOptionAudio once the segment is Ready.
/// </summary>
public class QuestionAudioGeneration
{
    public Guid GenerationId { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public string Segment { get; set; } = "Question";
    public Guid? OptionId { get; set; }
    public AudioGenerationStatus Status { get; set; } = AudioGenerationStatus.Pending;
    public string ContentSha256 { get; set; } = string.Empty;
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LockedUntil { get; set; }
    public string? AudioStorageKey { get; set; }
    public decimal? AudioDurationSeconds { get; set; }
    public string? TtsCacheKey { get; set; }
    public string? Voice { get; set; }
    public string? ModelVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Optimistic concurrency token. A worker claim also uses it as the lease identifier, so any
    // edit, manual upload or retry made while a segment is Processing invalidates the stale result.
    public Guid Version { get; set; } = Guid.NewGuid();
    // Non-null selects local Agent processing instead of the server TTS worker.
    public Guid? LocalRequestedBy { get; set; }
    public Guid? LocalRequestKey { get; set; }
    public Guid? LocalAgentId { get; set; }
    public string? LocalLeaseHash { get; set; }
    public string? LocalUploadKey { get; set; }
    public string? LocalLanguage { get; set; }
    public string? LocalModelId { get; set; }
    public Question Question { get; set; } = null!;
    public QuestionOption? Option { get; set; }
}
