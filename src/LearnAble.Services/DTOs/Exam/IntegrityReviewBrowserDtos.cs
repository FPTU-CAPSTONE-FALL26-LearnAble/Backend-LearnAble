namespace LearnAble.BE.Services.DTOs;

public sealed record IntegrityReviewSearch(string? Status = null, string? Source = null, string? ReasonCode = null,
    string? IncidentStatus = null, Guid? ScheduleId = null, Guid? ExamShiftId = null, string? StudentKeyword = null,
    DateTimeOffset? FlaggedFrom = null, DateTimeOffset? FlaggedTo = null, int Page = 1, int PageSize = 20, string Sort = "UpdatedDesc");
public sealed record IntegrityReviewSummaryDto(Guid AttemptId, Guid StudentId, string UserCode, string StudentName,
    Guid ScheduleId, Guid ExamShiftId, string RoomName, string AttemptStatus, string Status, Guid Revision,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid? ResolvedBy, DateTimeOffset? ResolvedAt,
    string[] Sources, int ReportCount, string? LatestReason, DateTimeOffset? LastFlaggedAt, int OngoingIncidentCount);
public sealed record SignalIncidentDto(Guid IncidentId, DateTimeOffset LastSeenAt, DateTimeOffset DetectedAt,
    DateTimeOffset? RecoveredAt, DateTimeOffset? EndedAt, string Status, long DurationMs, Guid? IntegrityEventId, long FromOffsetMs, long ToOffsetMs);
