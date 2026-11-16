namespace LearnAble.BE.Services.DTOs;

public sealed record ExamReportFilter(Guid? ShiftId = null, Guid? RoomId = null, string? StudentKeyword = null,
    string? AttendanceStatus = null, string? AttemptStatus = null, string? GradingStatus = null,
    string? IntegrityStatus = null, string? Source = null, int Page = 1, int PageSize = 20);
public sealed record ExamReportMetadataDto(Guid ReportId, Guid ExamSubjectId, string ExamName, string SubjectName,
    string SemesterName, decimal PassScore, DateTimeOffset GeneratedAt, string ReleaseStatus, int ScheduleCount,
    int ReleasedScheduleCount, string Filters, string DisplayTimeZone = "Asia/Ho_Chi_Minh");
public sealed record ExamReportStudentDto(Guid EnrollmentId, Guid StudentId, string StudentCode, string StudentName,
    Guid ScheduleId, Guid ShiftId, string ShiftName, Guid RoomId, string RoomName, string? SeatCode,
    string AttendanceStatus, string ParticipationStatus, Guid? AttemptId, string AttemptStatus,
    DateTimeOffset? CheckedInAt, DateTimeOffset? CheckedOutAt, DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt,
    DateTimeOffset? DeadlineAt, string? SubmissionReason, string GradingStatus, decimal? TotalScore, decimal? MaxScore,
    decimal? NormalizedScore, bool ScoreEligible, bool? Passed, string IntegrityStatus, string[] Sources,
    int ReportCount, Guid? ResolvedBy, DateTimeOffset? ResolvedAt, string? DecisionReason);
public sealed record ExamReportIncidentDto(Guid EventId, Guid AttemptId, string StudentCode, string StudentName,
    string ShiftName, string RoomName, string Source, string? ActorName, string? ActorRole, string? ReasonCode,
    string Reason, string? ReportKind, DateTimeOffset CreatedAt, long? AttemptOffsetMs,
    DateTimeOffset? LastSeenAt, DateTimeOffset? DetectedAt, DateTimeOffset? RecoveredAt, DateTimeOffset? EndedAt,
    string SignalStatus, long? DurationSeconds, string IntegrityStatus, Guid? ResolvedBy, DateTimeOffset? ResolvedAt,
    string? DecisionReason, string VideoEvidence, string ActivityEvidence);
public sealed record ExamReportSummaryDto(int Registered, int DistinctStudents, int Present, int Absent,
    int NotCheckedIn, int UnknownAttendance, int NotStarted, int Active, int Submitted, int Cancelled,
    int GradingComplete, int NeedsManual, int Ungraded, int UnreviewedResults, int UnconfirmedMarking,
    int EligibleScores, int Passed, int Failed, decimal? ParticipationRate, decimal? PassRate,
    decimal? AverageScore, decimal? MedianScore, decimal? MinimumScore, decimal? MaximumScore,
    int FlaggedAttempts, int ReportCount, int PendingReviews, int DismissedReviews, int InvalidatedAttempts,
    int ManualReports, int SystemReports);
public sealed record ExamReportHistogramBinDto(string Label, decimal LowerBound, decimal UpperBound, bool IncludesUpperBound, int Count);
public sealed record ExamReportGroupDto(Guid Id, string Name, int Registered, int Present, int EligibleScores,
    decimal? AverageScore, int FlaggedAttempts);
public sealed record ExamReportOverviewDto(ExamReportMetadataDto Metadata, ExamReportSummaryDto Summary,
    IReadOnlyList<ExamReportHistogramBinDto> Histogram, IReadOnlyList<ExamReportGroupDto> Rooms, IReadOnlyList<ExamReportGroupDto> Shifts);
public sealed record ExamReportStudentsDto(ExamReportMetadataDto Metadata, PagedResult<ExamReportStudentDto> Students);
public sealed record ExamReportIncidentsDto(ExamReportMetadataDto Metadata, PagedResult<ExamReportIncidentDto> Incidents);
public sealed record ExamReportDocument(ExamReportOverviewDto Overview, IReadOnlyList<ExamReportStudentDto> Students,
    IReadOnlyList<ExamReportIncidentDto> Incidents);
public sealed record ExamReportFile(byte[] Content, string ContentType, string FileName);
