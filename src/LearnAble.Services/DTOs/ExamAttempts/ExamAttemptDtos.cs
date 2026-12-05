using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;

// Kind selects the shape: Single/Multiple use SelectedOptionIds, Essay uses Text. Empty clears.
public sealed record AnswerPayloadDto(QuestionType Kind, IReadOnlyList<Guid>? SelectedOptionIds, string? Text,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? SourceCode = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? LanguageCode = null);
public sealed record AnswerOperationDto(Guid OperationId, Guid AttemptQuestionId, long BaseRevision, long Revision, AnswerPayloadDto Answer);
public sealed record SubmitAttemptRequest(Guid OperationId, IReadOnlyList<AnswerOperationDto> FinalAnswers);

public sealed record AttemptPlaybackDto(string Url, DateTimeOffset ExpiresAt);
public sealed record StudentOptionDto(Guid OptionId, int Position, string Label, string Content, AttemptPlaybackDto? Audio);
public sealed record StudentQuestionDto(
    Guid AttemptQuestionId,
    QuestionType QuestionType,
    int Position,
    string Content,
    int? MaxWords,
    AttemptPlaybackDto? Audio,
    IReadOnlyList<StudentOptionDto> Options,
    IReadOnlyList<ExamImageView>? Images = null,
    string? AnswerFormat = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] LearnAble.BE.Services.Coding.CodingQuestionView? Coding = null
);
public sealed record StoredAnswerDto(Guid AttemptQuestionId, AnswerPayloadDto Answer, long Revision, Guid LastOperationId, DateTimeOffset ServerSavedAt);
public sealed record AnswerRevisionDto(Guid AttemptQuestionId, long Revision);
public sealed record ExamReceiptDto(
    Guid ReceiptId,
    Guid AttemptId,
    ExamAttemptStatus Status,
    ExamSubmissionReason Reason,
    DateTimeOffset SubmittedAt,
    DateTimeOffset FinalizedAt,
    DateTimeOffset DeadlineAt,
    IReadOnlyList<AnswerRevisionDto> AnswerRevisions,
    string AnswerDigest,
    int DigestVersion
);
public sealed record ExamAttemptSessionDto(
    Guid AttemptId,
    Guid EnrollmentId,
    Guid ExamScheduleId,
    Guid ExamPaperId,
    int PaperVersion,
    ExamAttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset DeadlineAt,
    DateTimeOffset ServerNow,
    long RemainingSeconds,
    int DurationMinutes,
    int ExtraTimeMinutes,
    int SnapshotVersion,
    IReadOnlyList<StudentQuestionDto> Questions,
    IReadOnlyList<StoredAnswerDto> Answers,
    ExamReceiptDto? Receipt,
    ExamScenarioView? Scenario = null
);
public sealed record ExamAttemptStartResult(ExamAttemptSessionDto Session, bool Created);

public sealed record SaveAnswerResultDto(
    Guid AttemptId,
    Guid AttemptQuestionId,
    Guid OperationId,
    long AcceptedRevision,
    DateTimeOffset ServerSavedAt,
    DateTimeOffset ServerNow,
    DateTimeOffset DeadlineAt,
    ExamAttemptStatus Status
);

public enum FinalAnswerOutcome
{
    Accepted,
    AlreadyAccepted,
    NotApplied
}

public sealed record FinalAnswerResultDto(Guid OperationId, FinalAnswerOutcome Outcome, long? AcceptedRevision, string? Reason);
public sealed record SubmitAttemptResultDto(ExamReceiptDto Receipt, IReadOnlyList<FinalAnswerResultDto> FinalAnswerResults, DateTimeOffset ServerNow);

public sealed record OperationStatusDto(Guid OperationId, bool Found, ExamOperationType? OperationType, long? AcceptedRevision, DateTimeOffset? ProcessedAt);
public sealed record OperationStatusResultDto(Guid AttemptId, IReadOnlyList<OperationStatusDto> Operations, DateTimeOffset ServerNow);
