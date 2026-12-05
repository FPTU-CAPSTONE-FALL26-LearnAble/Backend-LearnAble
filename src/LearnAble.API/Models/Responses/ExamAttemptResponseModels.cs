using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record AnswerPayloadResponseModel(QuestionType Kind, IReadOnlyList<Guid>? SelectedOptionIds, string? Text,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? SourceCode = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? LanguageCode = null);
public sealed record PlaybackResponseModel(string Url, DateTimeOffset ExpiresAt);
public sealed record StudentOptionResponseModel(Guid OptionId, int Position, string Label, string Content, PlaybackResponseModel? Audio);
public sealed record StudentQuestionResponseModel(
    Guid AttemptQuestionId,
    QuestionType QuestionType,
    int Position,
    string Content,
    int? MaxWords,
    PlaybackResponseModel? Audio,
    IReadOnlyList<StudentOptionResponseModel> Options,
    IReadOnlyList<ExamImageViewResponseModel>? Images = null,
    string? AnswerFormat = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] LearnAble.BE.Services.Coding.CodingQuestionView? Coding = null
);
public sealed record StoredAnswerResponseModel(Guid AttemptQuestionId, AnswerPayloadResponseModel Answer, long Revision, Guid LastOperationId, DateTimeOffset ServerSavedAt);
public sealed record AnswerRevisionResponseModel(Guid AttemptQuestionId, long Revision);
public sealed record ExamReceiptResponseModel(
    Guid ReceiptId,
    Guid AttemptId,
    ExamAttemptStatus Status,
    ExamSubmissionReason Reason,
    DateTimeOffset SubmittedAt,
    DateTimeOffset FinalizedAt,
    DateTimeOffset DeadlineAt,
    IReadOnlyList<AnswerRevisionResponseModel> AnswerRevisions,
    string AnswerDigest,
    int DigestVersion
);
public sealed record ExamAttemptSessionResponseModel(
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
    IReadOnlyList<StudentQuestionResponseModel> Questions,
    IReadOnlyList<StoredAnswerResponseModel> Answers,
    ExamReceiptResponseModel? Receipt,
    ExamScenarioResponseModel? Scenario = null
);
public sealed record SaveAnswerResponseModel(
    Guid AttemptId,
    Guid AttemptQuestionId,
    Guid OperationId,
    long AcceptedRevision,
    DateTimeOffset ServerSavedAt,
    DateTimeOffset ServerNow,
    DateTimeOffset DeadlineAt,
    ExamAttemptStatus Status
);
public sealed record FinalAnswerResultResponseModel(Guid OperationId, FinalAnswerOutcome Outcome, long? AcceptedRevision, string? Reason);
public sealed record SubmitAttemptResponseModel(ExamReceiptResponseModel Receipt, IReadOnlyList<FinalAnswerResultResponseModel> FinalAnswerResults, DateTimeOffset ServerNow);
public sealed record OperationStatusResponseModel(Guid OperationId, bool Found, ExamOperationType? OperationType, long? AcceptedRevision, DateTimeOffset? ProcessedAt);
public sealed record OperationStatusListResponseModel(Guid AttemptId, IReadOnlyList<OperationStatusResponseModel> Operations, DateTimeOffset ServerNow);
