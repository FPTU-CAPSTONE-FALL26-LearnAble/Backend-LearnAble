namespace LearnAble.BE.Repositories.Entities;

public sealed class ExamPaperScenarioAudio
{
    public Guid ExamPaperId { get; set; }
    public ExamPaper Paper { get; set; } = null!;
    public string Bucket { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ContentType { get; set; } = "audio/wav";
    public long SizeBytes { get; set; }
    public string SourceHash { get; set; } = "";
    public string? ContentSha256 { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class ExamPaperScenarioAudioGeneration
{
    public Guid JobId { get; set; } = Guid.NewGuid();
    public Guid? LocalAgentId { get; set; }
    public string? LocalLeaseHash { get; set; }
    public string? LocalUploadKey { get; set; }
    public string Language { get; set; } = "vi";
    public string? VoiceId { get; set; }
    public string? ModelId { get; set; }
    public string? ModelVersion { get; set; }
    public Guid ExamPaperId { get; set; }
    public ExamPaper Paper { get; set; } = null!;
    public string Status { get; set; } = "Pending";
    public string SourceHash { get; set; } = "";
    public Guid Revision { get; set; } = Guid.NewGuid();
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LockedUntil { get; set; }
    public string? ErrorCode { get; set; }
}
