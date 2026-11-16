using LearnAble.BE.API.Models.Common;
namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamReportMetadataResponseModel(Guid ReportId, Guid ExamSubjectId, string ExamName, string SubjectName,
    string SemesterName, decimal PassScore, DateTimeOffset GeneratedAt, string ReleaseStatus, int ScheduleCount,
    int ReleasedScheduleCount, string Filters, string DisplayTimeZone = "Asia/Ho_Chi_Minh");
public sealed record ExamReportStudentResponseModel(Guid EnrollmentId, Guid StudentId, string StudentCode, string StudentName,
    Guid ScheduleId, Guid ShiftId, string ShiftName, Guid RoomId, string RoomName, string? SeatCode,
    string AttendanceStatus, string ParticipationStatus, Guid? AttemptId, string AttemptStatus,
    DateTimeOffset? CheckedInAt, DateTimeOffset? CheckedOutAt, DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt,
    DateTimeOffset? DeadlineAt, string? SubmissionReason, string GradingStatus, decimal? TotalScore, decimal? MaxScore,
    decimal? NormalizedScore, bool ScoreEligible, bool? Passed, string IntegrityStatus, string[] Sources,
    int ReportCount, Guid? ResolvedBy, DateTimeOffset? ResolvedAt, string? DecisionReason);
public sealed record ExamReportIncidentResponseModel(Guid EventId, Guid AttemptId, string StudentCode, string StudentName,
    string ShiftName, string RoomName, string Source, string? ActorName, string? ActorRole, string? ReasonCode,
    string Reason, string? ReportKind, DateTimeOffset CreatedAt, long? AttemptOffsetMs,
    DateTimeOffset? LastSeenAt, DateTimeOffset? DetectedAt, DateTimeOffset? RecoveredAt, DateTimeOffset? EndedAt,
    string SignalStatus, long? DurationSeconds, string IntegrityStatus, Guid? ResolvedBy, DateTimeOffset? ResolvedAt,
    string? DecisionReason, string VideoEvidence, string ActivityEvidence);
public sealed record ExamReportSummaryResponseModel(int Registered, int DistinctStudents, int Present, int Absent,
    int NotCheckedIn, int UnknownAttendance, int NotStarted, int Active, int Submitted, int Cancelled,
    int GradingComplete, int NeedsManual, int Ungraded, int UnreviewedResults, int UnconfirmedMarking,
    int EligibleScores, int Passed, int Failed, decimal? ParticipationRate, decimal? PassRate,
    decimal? AverageScore, decimal? MedianScore, decimal? MinimumScore, decimal? MaximumScore,
    int FlaggedAttempts, int ReportCount, int PendingReviews, int DismissedReviews, int InvalidatedAttempts,
    int ManualReports, int SystemReports);
public sealed record ExamReportHistogramBinResponseModel(string Label, decimal LowerBound, decimal UpperBound, bool IncludesUpperBound, int Count);
public sealed record ExamReportGroupResponseModel(Guid Id, string Name, int Registered, int Present, int EligibleScores,
    decimal? AverageScore, int FlaggedAttempts);
public sealed record ExamReportOverviewResponseModel(ExamReportMetadataResponseModel Metadata, ExamReportSummaryResponseModel Summary,
    IReadOnlyList<ExamReportHistogramBinResponseModel> Histogram, IReadOnlyList<ExamReportGroupResponseModel> Rooms, IReadOnlyList<ExamReportGroupResponseModel> Shifts);
public sealed record ExamReportStudentsResponseModel(ExamReportMetadataResponseModel Metadata, PagedResponseModel<ExamReportStudentResponseModel> Students);
public sealed record ExamReportIncidentsResponseModel(ExamReportMetadataResponseModel Metadata, PagedResponseModel<ExamReportIncidentResponseModel> Incidents);
