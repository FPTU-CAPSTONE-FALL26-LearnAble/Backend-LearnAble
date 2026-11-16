namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record IntegrityReviewSummaryResponseModel(Guid AttemptId, Guid StudentId, string UserCode, string StudentName,
    Guid ScheduleId, Guid ExamShiftId, string RoomName, string AttemptStatus, string Status, Guid Revision,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid? ResolvedBy, DateTimeOffset? ResolvedAt,
    string[] Sources, int ReportCount, string? LatestReason, DateTimeOffset? LastFlaggedAt, int OngoingIncidentCount);
public sealed record SignalIncidentResponseModel(Guid IncidentId, DateTimeOffset LastSeenAt, DateTimeOffset DetectedAt,
    DateTimeOffset? RecoveredAt, DateTimeOffset? EndedAt, string Status, long DurationMs, Guid? IntegrityEventId, long FromOffsetMs, long ToOffsetMs);
