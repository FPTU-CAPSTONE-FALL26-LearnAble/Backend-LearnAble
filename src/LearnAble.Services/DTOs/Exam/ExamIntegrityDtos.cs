namespace LearnAble.BE.Services.DTOs;

public sealed record ReportExamIntegrityRequest(Guid OperationId, string ReportKind, string Reason, long? AttemptOffsetMs);
public sealed record ResolveExamIntegrityRequest(Guid OperationId, string Decision, string Reason);
public sealed record ExamIntegrityEventDto(Guid EventId, Guid? ActorId, Guid OperationId, string EventType,
    string? ReportKind, string Reason, long? AttemptOffsetMs, DateTimeOffset CreatedAt, string Source = "Manual", string? ReasonCode = null, string? ActorName = null, string? ActorRole = null);
public sealed record ExamIntegrityReviewDto(Guid AttemptId, Guid ScheduleId, string Status, Guid Revision,
    DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt, DateTimeOffset? ResolvedAt, Guid? ResolvedBy, string? DecisionReason,
    PagedResult<ExamIntegrityEventDto> Events, IReadOnlyList<SignalIncidentDto>? SignalIncidents = null);
public sealed record ExamIntegrityListItemDto(Guid AttemptId, Guid StudentId, string UserCode, string StudentName,
    string Status, Guid Revision, DateTimeOffset UpdatedAt, DateTimeOffset? ResolvedAt, Guid? ResolvedBy);
