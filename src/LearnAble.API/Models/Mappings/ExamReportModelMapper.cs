using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;

public static class ExamReportModelMapper
{
    public static ExamReportMetadataResponseModel ToResponseModel(this ExamReportMetadataDto dto)
    {
        return new(dto.ReportId, dto.ExamSubjectId, dto.ExamName, dto.SubjectName, dto.SemesterName, dto.PassScore, dto.GeneratedAt, dto.ReleaseStatus, dto.ScheduleCount, dto.ReleasedScheduleCount, dto.Filters, dto.DisplayTimeZone);
    }
    public static ExamReportStudentResponseModel ToResponseModel(this ExamReportStudentDto dto)
    {
        return new(dto.EnrollmentId, dto.StudentId, dto.StudentCode, dto.StudentName, dto.ScheduleId, dto.ShiftId, dto.ShiftName, dto.RoomId, dto.RoomName, dto.SeatCode, dto.AttendanceStatus, dto.ParticipationStatus, dto.AttemptId, dto.AttemptStatus, dto.CheckedInAt, dto.CheckedOutAt, dto.StartedAt, dto.SubmittedAt, dto.DeadlineAt, dto.SubmissionReason, dto.GradingStatus, dto.TotalScore, dto.MaxScore, dto.NormalizedScore, dto.ScoreEligible, dto.Passed, dto.IntegrityStatus, dto.Sources, dto.ReportCount, dto.ResolvedBy, dto.ResolvedAt, dto.DecisionReason);
    }
    public static ExamReportIncidentResponseModel ToResponseModel(this ExamReportIncidentDto dto)
    {
        return new(dto.EventId, dto.AttemptId, dto.StudentCode, dto.StudentName, dto.ShiftName, dto.RoomName, dto.Source, dto.ActorName, dto.ActorRole, dto.ReasonCode, dto.Reason, dto.ReportKind, dto.CreatedAt, dto.AttemptOffsetMs, dto.LastSeenAt, dto.DetectedAt, dto.RecoveredAt, dto.EndedAt, dto.SignalStatus, dto.DurationSeconds, dto.IntegrityStatus, dto.ResolvedBy, dto.ResolvedAt, dto.DecisionReason, dto.VideoEvidence, dto.ActivityEvidence);
    }
    public static ExamReportSummaryResponseModel ToResponseModel(this ExamReportSummaryDto dto)
    {
        return new(dto.Registered, dto.DistinctStudents, dto.Present, dto.Absent, dto.NotCheckedIn, dto.UnknownAttendance, dto.NotStarted, dto.Active, dto.Submitted, dto.Cancelled, dto.GradingComplete, dto.NeedsManual, dto.Ungraded, dto.UnreviewedResults, dto.UnconfirmedMarking, dto.EligibleScores, dto.Passed, dto.Failed, dto.ParticipationRate, dto.PassRate, dto.AverageScore, dto.MedianScore, dto.MinimumScore, dto.MaximumScore, dto.FlaggedAttempts, dto.ReportCount, dto.PendingReviews, dto.DismissedReviews, dto.InvalidatedAttempts, dto.ManualReports, dto.SystemReports);
    }
    public static ExamReportHistogramBinResponseModel ToResponseModel(this ExamReportHistogramBinDto dto)
    {
        return new(dto.Label, dto.LowerBound, dto.UpperBound, dto.IncludesUpperBound, dto.Count);
    }
    public static ExamReportGroupResponseModel ToResponseModel(this ExamReportGroupDto dto)
    {
        return new(dto.Id, dto.Name, dto.Registered, dto.Present, dto.EligibleScores, dto.AverageScore, dto.FlaggedAttempts);
    }
    public static ExamReportOverviewResponseModel ToResponseModel(this ExamReportOverviewDto dto)
    {
        return new(dto.Metadata.ToResponseModel(), dto.Summary.ToResponseModel(), dto.Histogram.Select(item => item.ToResponseModel()).ToList(), dto.Rooms.Select(item => item.ToResponseModel()).ToList(), dto.Shifts.Select(item => item.ToResponseModel()).ToList());
    }
    public static ExamReportStudentsResponseModel ToResponseModel(this ExamReportStudentsDto dto)
    {
        return new(dto.Metadata.ToResponseModel(), dto.Students.ToSchedulingResponse(item => item.ToResponseModel()));
    }
    public static ExamReportIncidentsResponseModel ToResponseModel(this ExamReportIncidentsDto dto)
    {
        return new(dto.Metadata.ToResponseModel(), dto.Incidents.ToSchedulingResponse(item => item.ToResponseModel()));
    }
    public static ExamReportFilter ToServiceDto(this ExamReportRequestModel model)
    {
        return new(model.ShiftId, model.RoomId, model.StudentKeyword, model.AttendanceStatus, model.AttemptStatus,
            model.GradingStatus, model.IntegrityStatus, model.Source, model.Page, model.PageSize);
    }
}
