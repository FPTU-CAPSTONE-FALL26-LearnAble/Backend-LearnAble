using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;

/// <summary>
/// One spoken segment. OptionId is null for the question text. GenerationStatus is null when the segment has
/// never been queued for TTS (for example audio that was only uploaded by hand before TTS existed).
/// </summary>
public sealed record AudioSegmentDto(
    Guid QuestionId,
    Guid? OptionId,
    short? DisplayOrder,
    AudioGenerationStatus? GenerationStatus,
    bool HasAudio,
    int AttemptCount,
    string? LastError,
    decimal? DurationSeconds,
    DateTimeOffset? NextAttemptAt,
    DateTimeOffset? UpdatedAt,
    string Segment = "Question"
);

/// <summary>Ready + Pending + Processing + Failed + Missing = TotalSegments.</summary>
public sealed record AudioGenerationSummaryDto(
    int Questions,
    int TotalSegments,
    int Ready,
    int Pending,
    int Processing,
    int Failed,
    int Missing,
    bool WorkerEnabled,
    IReadOnlyList<AudioSegmentDto> FailedSegments
);

public sealed record QuestionAudioGenerationDto(
    Guid QuestionId,
    int TotalSegments,
    int Ready,
    bool WorkerEnabled,
    IReadOnlyList<AudioSegmentDto> Segments
);

public sealed class AudioGenerationQuery
{
    public Guid SubjectId { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? ExamTypeId { get; set; }
}

/// <summary>Scope is a subject (optionally narrowed) or one question.</summary>
public sealed record AudioGenerationRetryRequest(Guid? SubjectId, Guid? TopicId, Guid? ExamTypeId, Guid? QuestionId, bool IncludeMissing);

/// <summary>Requeued: Failed segments reset to Pending. Queued: segments without audio queued for the first time.</summary>
public sealed record AudioGenerationRetryResultDto(int Requeued, int Queued);
