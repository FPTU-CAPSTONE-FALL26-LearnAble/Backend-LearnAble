using System.Text.Json;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
namespace LearnAble.BE.Services.Implementations;

public sealed class ExamReportService(IExamReportRepository repository, IUniversityAccessContext actor,
    IExamReportFileWriter writer, TimeProvider time, IOptions<ExamReportSettings> settings) : IExamReportService
{
    public async Task<ExamReportOverviewDto> OverviewAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token)
    {
        return (await LoadAsync(examSubjectId, filter, token)).Overview;
    }
    public async Task<ExamReportStudentsDto> StudentsAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token)
    {
        var document = await LoadAsync(examSubjectId, filter, token);
        return new(document.Overview.Metadata, Page(document.Students, filter));
    }
    public async Task<ExamReportIncidentsDto> IncidentsAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token)
    {
        var document = await LoadAsync(examSubjectId, filter, token);
        return new(document.Overview.Metadata, Page(document.Incidents, filter));
    }
    private static PagedResult<T> Page<T>(IReadOnlyList<T> rows, ExamReportFilter filter)
    {
        return new PagedResult<T>
        {
            PageNumber = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = rows.Count,
            Items = rows.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToList()
        };
    }
    public async Task<ExamReportFile> ExportAsync(Guid examSubjectId, ExamReportFilter filter, string format, string section, CancellationToken token)
    {
        if (format is not ("xlsx" or "csv") || section is not ("overview" or "students" or "incidents"))
        {
            throw Invalid("Use format xlsx/csv and section overview/students/incidents.");
        }
        var document = await LoadAsync(examSubjectId, filter, token);
        token.ThrowIfCancellationRequested();
        var file = writer.Create(document, format, section);
        await repository.AuditExportAsync(actor.UserId!.Value, actor.UniversityId!.Value, examSubjectId, format,
            document.Overview.Metadata.Filters, document.Students.Count, document.Incidents.Count, document.Overview.Metadata.GeneratedAt, token);
        return file;
    }
    private static ExamReportException Invalid(string message) => new(ExamReportError.InvalidRequest, "INVALID_REPORT_FILTER", message);
    private async Task<ExamReportDocument> LoadAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token)
    {
        if (actor.Role != "Examiner" || !actor.UserId.HasValue || !actor.UniversityId.HasValue || actor.IsSystemAdministrator)
        {
            throw new ExamReportException(ExamReportError.Forbidden, "REPORT_FORBIDDEN", "An Examiner in the university is required.");
        }
        Validate(filter);
        ExamReportData? data;
        try
        {
            data = await repository.LoadAsync(examSubjectId, actor.UniversityId.Value,
                new ExamReportScope(filter.ShiftId, filter.RoomId, filter.StudentKeyword, filter.AttendanceStatus, filter.AttemptStatus, filter.GradingStatus, filter.IntegrityStatus, filter.Source), settings.Value.MaxEnrollments, settings.Value.MaxIncidents, token);
        }
        catch (ExamReportLimitException)
        {
            throw new ExamReportException(ExamReportError.TooLarge, "REPORT_TOO_LARGE", "Report exceeds the configured row limit. Narrow the filters; no data was truncated.");
        }
        if (data is null)
        {
            throw new ExamReportException(ExamReportError.NotFound, "REPORT_NOT_FOUND", "Exam subject not found.");
        }
        return Build(data, filter, time.GetUtcNow());
    }
    public static void Validate(ExamReportFilter filter)
    {
        if (filter.Page < 1 || filter.Page > 10000 || filter.PageSize < 1 || filter.PageSize > 100 || filter.StudentKeyword?.Length > 200 ||
            filter.AttendanceStatus is not (null or "NotCheckedIn" or "Present" or "Absent" or "CheckedOut" or "Unknown") ||
            filter.AttemptStatus is not (null or "NotStarted" or "Active" or "Submitted" or "Cancelled") ||
            filter.GradingStatus is not (null or "NotGraded" or "Pending" or "NeedsManual" or "Complete") ||
            filter.IntegrityStatus is not (null or "None" or "PendingReview" or "Dismissed" or "Invalidated") ||
            filter.Source is not (null or "Manual" or "System"))
        {
            throw Invalid("Invalid report filters or pagination.");
        }
    }
    public static ExamReportDocument Build(ExamReportData data, ExamReportFilter filter, DateTimeOffset now)
    {
        var matchedEvents = data.Incidents.Where(entry => filter.Source is null || entry.Source == filter.Source).ToLookup(entry => entry.AttemptId);
        var raw = data.Students.Where(row =>
            (filter.AttendanceStatus is null || (row.AttendanceStatus ?? "Unknown") == filter.AttendanceStatus) &&
            (filter.AttemptStatus is null || (row.AttemptStatus ?? "NotStarted") == filter.AttemptStatus) &&
            (filter.GradingStatus is null || (row.GradingStatus ?? "NotGraded") == filter.GradingStatus) &&
            (filter.IntegrityStatus is null || row.IntegrityStatus == filter.IntegrityStatus) &&
            (filter.Source is null || (row.AttemptId.HasValue && matchedEvents.Contains(row.AttemptId.Value)))).ToList();
        var releasedSchedules = data.Schedules.Where(schedule => schedule.ReleasedAt.HasValue)
            .Select(schedule => schedule.ScheduleId).ToHashSet();
        var students = raw.Select(row => Student(row, data.Header.PassScore, releasedSchedules.Contains(row.ScheduleId),
            row.AttemptId.HasValue ? matchedEvents[row.AttemptId.Value].ToList() : new List<ExamReportIncidentData>())).ToList();
        var byAttempt = students.Where(row => row.AttemptId.HasValue).ToDictionary(row => row.AttemptId!.Value);
        var incidents = data.Incidents.Where(entry => byAttempt.ContainsKey(entry.AttemptId) && (filter.Source is null || entry.Source == filter.Source))
            .OrderByDescending(entry => entry.CreatedAt).ThenBy(entry => entry.EventId).Select(entry =>
            {
                var student = byAttempt[entry.AttemptId];
                var signalStatus = SignalStatus(entry);
                long? duration = entry.LastSeenAt.HasValue ? Math.Max(0, (long)((entry.RecoveredAt ?? entry.EndedAt ?? now) - entry.LastSeenAt.Value).TotalSeconds) : null;
                return new ExamReportIncidentDto(entry.EventId, entry.AttemptId, student.StudentCode, student.StudentName, student.ShiftName,
                    student.RoomName, entry.Source, entry.ActorName, entry.ActorRole, entry.ReasonCode, entry.Reason, entry.ReportKind,
                    entry.CreatedAt, entry.AttemptOffsetMs, entry.LastSeenAt, entry.DetectedAt, entry.RecoveredAt, entry.EndedAt, signalStatus,
                    duration, student.IntegrityStatus, student.ResolvedBy, student.ResolvedAt, student.DecisionReason, entry.VideoEvidence,
                    entry.HasActivityLogs ? "Available" : "NoLogs");
            }).ToList();
        var scores = students.Where(row => row.ScoreEligible).Select(row => row.NormalizedScore!.Value).Order().ToList();
        var present = students.Count(row => row.ParticipationStatus != "Absent" && row.AttendanceStatus is "Present" or "CheckedOut");
        var absent = students.Count(row => row.ParticipationStatus == "Absent");
        var notCheckedIn = students.Count(row => row.ParticipationStatus != "Absent" && row.AttendanceStatus == "NotCheckedIn");
        var passed = students.Count(row => row.Passed == true);
        var summary = new ExamReportSummaryDto(students.Count, students.Select(row => row.StudentId).Distinct().Count(), present, absent,
            notCheckedIn, students.Count - present - absent - notCheckedIn, students.Count(row => row.AttemptStatus == "NotStarted"),
            students.Count(row => row.AttemptStatus == "Active"), students.Count(row => row.AttemptStatus == "Submitted"), students.Count(row => row.AttemptStatus == "Cancelled"),
            students.Count(row => row.GradingStatus == "Complete" && row.IntegrityStatus != "Invalidated"), students.Count(row => row.GradingStatus == "NeedsManual" && row.IntegrityStatus != "Invalidated"),
            students.Count(row => row.AttemptStatus == "Submitted" && row.GradingStatus == "NotGraded" && row.IntegrityStatus != "Invalidated"), raw.Count(row => row.GradingStatus is not null && !row.ReviewedAt.HasValue && row.IntegrityStatus != "Invalidated"),
            raw.Count(row => row.GradingStatus is not null && row.IntegrityStatus != "Invalidated" && row.HasEssay && (!row.MarkingCompletedAt.HasValue || !row.AssignedMarkerId.HasValue || row.MarkingCompletedBy != row.AssignedMarkerId)),
            scores.Count, passed, scores.Count - passed, students.Count == 0 ? null : (decimal)present / students.Count,
            scores.Count == 0 ? null : (decimal)passed / scores.Count, scores.Count == 0 ? null : scores.Average(),
            scores.Count == 0 ? null : (scores[(scores.Count - 1) / 2] + scores[scores.Count / 2]) / 2,
            scores.Count == 0 ? null : scores[0], scores.Count == 0 ? null : scores[^1], students.Count(row => row.ReportCount > 0), incidents.Count,
            students.Count(row => row.IntegrityStatus == "PendingReview"), students.Count(row => row.IntegrityStatus == "Dismissed"),
            students.Count(row => row.IntegrityStatus == "Invalidated"), incidents.Count(row => row.Source == "Manual"), incidents.Count(row => row.Source == "System"));
        var bounds = new decimal[] { 0, 2, 4, 5, 6, 8, 10 };
        var histogram = Enumerable.Range(0, 6).Select(index => new ExamReportHistogramBinDto(
            index == 5 ? "8-10" : $"{bounds[index]}-<{bounds[index + 1]}", bounds[index], bounds[index + 1], index == 5,
            scores.Count(score => score >= bounds[index] && (index == 5 ? score <= bounds[index + 1] : score < bounds[index + 1])))).ToList();
        var released = data.Schedules.Count(row => row.ReleasedAt.HasValue);
        var releaseStatus = released == 0 ? "Provisional" : released == data.Schedules.Count ? "Released" : "MixedRelease";
        var metadata = new ExamReportMetadataDto(Guid.NewGuid(), data.Header.ExamSubjectId, data.Header.ExamName, data.Header.SubjectName,
            data.Header.SemesterName, data.Header.PassScore, now, releaseStatus, data.Schedules.Count, released,
            JsonSerializer.Serialize(new { filter.ShiftId, filter.RoomId, filter.StudentKeyword, filter.AttendanceStatus, filter.AttemptStatus, filter.GradingStatus, filter.IntegrityStatus, filter.Source }));
        return new(new(metadata, summary, histogram, Groups(students, false), Groups(students, true)), students, incidents);
    }
    private static string SignalStatus(ExamReportIncidentData entry)
    {
        if (!entry.DetectedAt.HasValue) { return "NotApplicable"; }
        if (entry.RecoveredAt.HasValue) { return "Recovered"; }
        return entry.EndedAt.HasValue ? "EndedWithAttempt" : "Ongoing";
    }
    private static IReadOnlyList<ExamReportGroupDto> Groups(List<ExamReportStudentDto> students, bool shifts)
    {
        return students.GroupBy(row => shifts ? row.ShiftId : row.RoomId).Select(group =>
        {
            var scores = group.Where(row => row.ScoreEligible).Select(row => row.NormalizedScore!.Value).ToList();
            return new ExamReportGroupDto(group.Key, shifts ? group.First().ShiftName : group.First().RoomName, group.Count(),
                group.Count(row => row.ParticipationStatus != "Absent" && row.AttendanceStatus is "Present" or "CheckedOut"), scores.Count,
                scores.Count == 0 ? null : scores.Average(), group.Count(row => row.ReportCount > 0));
        }).OrderBy(row => row.Name).ThenBy(row => row.Id).ToList();
    }
    private static ExamReportStudentDto Student(ExamReportStudentData row, decimal passScore, bool released, List<ExamReportIncidentData> events)
    {
        var gradedEligible = row.AttemptStatus == "Submitted" && row.GradingStatus == "Complete" && row.ReviewedAt.HasValue &&
            row.IntegrityStatus is "None" or "Dismissed" && row.AttendanceStatus != "Absent" &&
            row.TotalScore.HasValue && row.MaxScore > 0 && row.TotalScore >= 0 && row.TotalScore <= row.MaxScore &&
            (!row.HasEssay || (row.MarkingCompletedAt.HasValue && row.AssignedMarkerId.HasValue && row.MarkingCompletedBy == row.AssignedMarkerId));
        string participation;
        if (row.IntegrityStatus == "Invalidated") { participation = "Invalidated"; }
        else if (row.AttendanceStatus == "Absent") { participation = "Absent"; }
        else if (row.AttemptId.HasValue) { participation = row.AttemptStatus ?? "Unknown"; }
        else if (row.AttendancePolicyVersion == 0) { participation = "Absent"; }
        else { participation = row.AttendanceStatus is "Present" or "CheckedOut" ? "NotStarted" : "NotCheckedIn"; }
        var policyZero = released && !row.AttemptId.HasValue && participation is ("Absent" or "NotStarted");
        var score = policyZero ? 0m : row.TotalScore;
        var eligible = gradedEligible || policyZero;
        decimal? normalized = policyZero ? 0m : row.TotalScore.HasValue && row.MaxScore > 0
            ? Math.Round(row.TotalScore.Value / row.MaxScore.Value * 10, 2, MidpointRounding.AwayFromZero) : null;
        return new(row.EnrollmentId, row.StudentId, row.StudentCode, row.StudentName, row.ScheduleId, row.ShiftId, row.ShiftName,
            row.RoomId, row.RoomName, row.SeatCode, row.AttendanceStatus ?? "Unknown", participation, row.AttemptId, row.AttemptStatus ?? "NotStarted",
            row.CheckedInAt, row.CheckedOutAt, row.StartedAt, row.SubmittedAt, row.DeadlineAt, row.SubmissionReason, row.GradingStatus ?? "NotGraded",
            score, row.MaxScore, normalized, eligible, policyZero ? false : eligible ? score >= passScore : null, row.IntegrityStatus,
            events.Select(entry => entry.Source).Distinct().Order().ToArray(), events.Count, row.ResolvedBy, row.ResolvedAt, row.DecisionReason);
    }
}
