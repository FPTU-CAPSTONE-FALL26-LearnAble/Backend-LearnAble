namespace LearnAble.BE.Repositories.Entities;

public sealed class MaterialSlide
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MaterialId { get; set; }
    public LearningMaterial Material { get; set; } = null!;
    public string SourceHash { get; set; } = "";
    public int PageNumber { get; set; }
    public string OriginalText { get; set; } = "";
    public string TtsText { get; set; } = "";
    public string ExtractionStatus { get; set; } = "EXTRACTED";
    public Guid? PublishedAudioId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SlideAudio
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SlideId { get; set; }
    public MaterialSlide Slide { get; set; } = null!;
    public int Version { get; set; }
    public string TextSnapshot { get; set; } = "";
    public string VoiceId { get; set; } = "";
    public decimal Speed { get; set; } = 1;
    public string ModelId { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public string Status { get; set; } = "PENDING";
    public string? ObjectKey { get; set; }
    public double? DurationSeconds { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ApprovedAt { get; set; }
}

public sealed class TtsGenerationJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AudioId { get; set; }
    public SlideAudio Audio { get; set; } = null!;
    public Guid LecturerId { get; set; }
    public Guid RequestKey { get; set; }
    public Guid? BatchId { get; set; }
    public Guid? AgentId { get; set; }
    public string Status { get; set; } = "PENDING";
    public int AttemptCount { get; set; }
    public string? LeaseHash { get; set; }
    public DateTimeOffset? LeaseExpiresAt { get; set; }
    public string? UploadKey { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class TtsAgentRegistration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LecturerId { get; set; }
    public Guid UniversityId { get; set; }
    public long SecurityVersion { get; set; }
    public string DeviceName { get; set; } = "";
    public string AgentVersion { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public string Capabilities { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RevokedAt { get; set; }
}
