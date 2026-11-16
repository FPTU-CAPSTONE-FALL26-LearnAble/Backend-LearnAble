namespace LearnAble.BE.Repositories.Queries;

public sealed record ExamReportScope(Guid? ShiftId, Guid? RoomId, string? StudentKeyword, string? AttendanceStatus = null, string? AttemptStatus = null,
    string? GradingStatus = null, string? IntegrityStatus = null, string? Source = null);
public sealed record ExamReportHeader(Guid ExamSubjectId, string ExamName, string SubjectName, string SemesterName, decimal PassScore);
public sealed record ExamReportSchedule(Guid ScheduleId, Guid ShiftId, string ShiftName, Guid RoomId, string RoomName, DateTimeOffset? ReleasedAt);
public sealed record ExamReportStudentData(Guid EnrollmentId, Guid StudentId, string StudentCode, string StudentName,
    Guid ScheduleId, Guid ShiftId, string ShiftName, Guid RoomId, string RoomName, string? SeatCode,
    int AttendancePolicyVersion, string? AttendanceStatus, DateTimeOffset? CheckedInAt, DateTimeOffset? CheckedOutAt,
    Guid? AttemptId, string? AttemptStatus, DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? DeadlineAt,
    string? SubmissionReason, decimal? TotalScore, decimal? MaxScore, string? GradingStatus, DateTimeOffset? ReviewedAt,
    bool HasEssay, Guid? AssignedMarkerId, Guid? MarkingCompletedBy, DateTimeOffset? MarkingCompletedAt,
    string IntegrityStatus, Guid? ResolvedBy, DateTimeOffset? ResolvedAt, string? DecisionReason);
public sealed record ExamReportIncidentData(Guid EventId, Guid AttemptId, string Source, string? ActorName, string? ActorRole,
    string? ReasonCode, string Reason, string? ReportKind, DateTimeOffset CreatedAt, long? AttemptOffsetMs,
    DateTimeOffset? LastSeenAt, DateTimeOffset? DetectedAt, DateTimeOffset? RecoveredAt, DateTimeOffset? EndedAt,
    string VideoEvidence, bool HasActivityLogs);
public sealed record ExamReportData(ExamReportHeader Header, List<ExamReportSchedule> Schedules,
    List<ExamReportStudentData> Students, List<ExamReportIncidentData> Incidents);
