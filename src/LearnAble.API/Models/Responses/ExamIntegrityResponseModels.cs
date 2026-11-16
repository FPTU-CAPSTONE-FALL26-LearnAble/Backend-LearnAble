namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamIntegrityEventResponseModel(Guid EventId, Guid? ActorId, Guid OperationId, string EventType,
    string? ReportKind, string Reason, long? AttemptOffsetMs, DateTimeOffset CreatedAt, string Source = "Manual", string? ReasonCode = null, string? ActorName = null, string? ActorRole = null);
public sealed record ExamIntegrityReviewResponseModel(Guid AttemptId, Guid ScheduleId, string Status, Guid Revision,
    DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt, DateTimeOffset? ResolvedAt, Guid? ResolvedBy, string? DecisionReason,
    PagedResponseModel<ExamIntegrityEventResponseModel> Events, IReadOnlyList<SignalIncidentResponseModel>? SignalIncidents = null);
public sealed record ExamIntegrityListItemResponseModel(Guid AttemptId, Guid StudentId, string UserCode, string StudentName,
    string Status, Guid Revision, DateTimeOffset UpdatedAt, DateTimeOffset? ResolvedAt, Guid? ResolvedBy);
