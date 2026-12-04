using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record AudioSegmentResponseModel(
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

public sealed record AudioGenerationSummaryResponseModel(
    int Questions,
    int TotalSegments,
    int Ready,
    int Pending,
    int Processing,
    int Failed,
    int Missing,
    bool WorkerEnabled,
    IReadOnlyList<AudioSegmentResponseModel> FailedSegments
);

public sealed record QuestionAudioGenerationResponseModel(
    Guid QuestionId,
    int TotalSegments,
    int Ready,
    bool WorkerEnabled,
    IReadOnlyList<AudioSegmentResponseModel> Segments
);

public sealed record AudioGenerationRetryResponseModel(int Requeued, int Queued);
