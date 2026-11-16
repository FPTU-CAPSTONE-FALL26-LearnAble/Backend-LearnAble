using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Implementations;

public sealed class ExamReportFileWriter : IExamReportFileWriter
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;
    private static readonly string[] StudentHeaders = { "Student code", "Student name", "Enrollment ID", "Student ID", "Schedule ID", "Shift", "Room", "Seat",
        "Attendance", "Participation", "Attempt ID", "Attempt status", "Checked in at (UTC+7)", "Checked out at (UTC+7)", "Started at (UTC+7)",
        "Submitted at (UTC+7)", "Deadline (UTC+7)", "Submission reason", "Grading status", "Raw score", "Maximum score", "Score /10",
        "Eligible for statistics", "Outcome", "Integrity status", "Report sources (filtered)", "Report count", "Resolved by (ID)", "Resolved at (UTC+7)", "Decision reason" };
    private static readonly string[] IncidentHeaders = { "Student code", "Student name", "Event ID", "Attempt ID", "Shift", "Room", "Source", "Reported by",
        "Reporter role", "Reason code", "Reason", "Report kind", "Reported at (UTC+7)", "Attempt offset (ms)", "Last signal (UTC+7)",
        "Detected at (UTC+7)", "Recovered at (UTC+7)", "Episode ended at (UTC+7)", "Signal status", "Interruption (seconds)",
        "Integrity status", "Resolved by (ID)", "Resolved at (UTC+7)", "Decision reason", "Video evidence", "Activity evidence" };

    public ExamReportFile Create(ExamReportDocument document, string format, string section)
    {
        var suffix = document.Overview.Metadata.GeneratedAt.UtcDateTime.ToString("yyyyMMdd_HHmmss", English);
        var name = $"LearnAble_Exam_Report_{document.Overview.Metadata.ExamSubjectId:N}_{suffix}";
        if (format == "csv")
        {
            var content = Csv(document, section);
            return new(content, "text/csv; charset=utf-8", $"{name}_{section}.csv");
        }
        using var workbook = new XLWorkbook();
        workbook.Properties.Title = "LearnAble Examination Report";
        workbook.Properties.Subject = document.Overview.Metadata.ReleaseStatus + " examination report";
        Overview(workbook.AddWorksheet("Overview"), document.Overview);
        Table(workbook.AddWorksheet("Student Results"), "STUDENT RESULTS", document.Overview.Metadata, StudentHeaders,
            document.Students.Select(StudentValues).ToList(), "Each row is one enrollment, not necessarily a distinct student. Blank scores are not zero. Outcome uses the raw pass threshold.");
        Table(workbook.AddWorksheet("Incidents and Reviews"), "INCIDENTS AND REVIEWS", document.Overview.Metadata, IncidentHeaders,
            document.Incidents.Select(IncidentValues).ToList(), "One row per report. Signal loss and missing recordings are not proof of misconduct. Evidence availability is based on stored metadata.");
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name + ".xlsx");
    }

    private static object?[] StudentValues(ExamReportStudentDto row) => new object?[]
    {
        row.StudentCode, row.StudentName, row.EnrollmentId, row.StudentId, row.ScheduleId, row.ShiftName, row.RoomName, row.SeatCode,
        row.AttendanceStatus, row.ParticipationStatus, row.AttemptId, row.AttemptStatus, row.CheckedInAt, row.CheckedOutAt,
        row.StartedAt, row.SubmittedAt, row.DeadlineAt, row.SubmissionReason, row.GradingStatus, row.TotalScore, row.MaxScore,
        row.NormalizedScore, row.ScoreEligible, Outcome(row.Passed),
        row.IntegrityStatus, string.Join(", ", row.Sources), row.ReportCount, row.ResolvedBy, row.ResolvedAt, row.DecisionReason
    };
    private static string Outcome(bool? passed)
    {
        if (!passed.HasValue) { return "NotDetermined"; }
        return passed.Value ? "Passed" : "Failed";
    }
    private static object?[] IncidentValues(ExamReportIncidentDto row) => new object?[]
    {
        row.StudentCode, row.StudentName, row.EventId, row.AttemptId, row.ShiftName, row.RoomName, row.Source, row.ActorName,
        row.ActorRole, row.ReasonCode, row.Reason, row.ReportKind, row.CreatedAt, row.AttemptOffsetMs, row.LastSeenAt, row.DetectedAt,
        row.RecoveredAt, row.EndedAt, row.SignalStatus, row.DurationSeconds, row.IntegrityStatus, row.ResolvedBy, row.ResolvedAt,
        row.DecisionReason, row.VideoEvidence, row.ActivityEvidence
    };
    private static List<object?[]> Metrics(ExamReportSummaryDto summary) => new()
    {
        new object?[] { "Registered enrollments", summary.Registered }, new object?[] { "Distinct students", summary.DistinctStudents },
        new object?[] { "Present (including checked out)", summary.Present }, new object?[] { "Absent", summary.Absent },
        new object?[] { "Not checked in", summary.NotCheckedIn }, new object?[] { "Unknown attendance", summary.UnknownAttendance },
        new object?[] { "Not started (includes absent)", summary.NotStarted }, new object?[] { "Active attempts", summary.Active },
        new object?[] { "Submitted attempts", summary.Submitted }, new object?[] { "Cancelled attempts", summary.Cancelled },
        new object?[] { "Grading complete", summary.GradingComplete }, new object?[] { "Needs manual grading", summary.NeedsManual },
        new object?[] { "Submitted without a result", summary.Ungraded }, new object?[] { "Results awaiting review", summary.UnreviewedResults },
        new object?[] { "Unconfirmed essay marking", summary.UnconfirmedMarking }, new object?[] { "Eligible scores", summary.EligibleScores },
        new object?[] { "Passed (raw threshold)", summary.Passed }, new object?[] { "Failed (raw threshold)", summary.Failed },
        new object?[] { "Participation rate", summary.ParticipationRate }, new object?[] { "Pass rate / eligible scores", summary.PassRate },
        new object?[] { "Average score /10", summary.AverageScore }, new object?[] { "Median score /10", summary.MedianScore },
        new object?[] { "Minimum score /10", summary.MinimumScore }, new object?[] { "Maximum score /10", summary.MaximumScore },
        new object?[] { "Flagged attempts", summary.FlaggedAttempts }, new object?[] { "Reports / incidents", summary.ReportCount },
        new object?[] { "Pending review", summary.PendingReviews }, new object?[] { "Dismissed reviews", summary.DismissedReviews },
        new object?[] { "Invalidated attempts", summary.InvalidatedAttempts }, new object?[] { "Manual reports", summary.ManualReports },
        new object?[] { "System reports", summary.SystemReports }
    };
    private static void Banner(IXLWorksheet sheet, string title, ExamReportMetadataDto metadata, int columns)
    {
        sheet.ShowGridLines = false;
        sheet.Style.Font.FontName = "Calibri";
        sheet.Style.Font.FontSize = 11;
        sheet.Range(1, 1, 2, columns).Merge().FirstCell().SetValue("LEARNABLE | " + title);
        sheet.Range(1, 1, 2, columns).Style.Fill.BackgroundColor = XLColor.FromHtml("#17324D");
        sheet.Range(1, 1, 2, columns).Style.Font.FontColor = XLColor.White;
        sheet.Range(1, 1, 2, columns).Style.Font.FontSize = 20;
        sheet.Range(1, 1, 2, columns).Style.Font.Bold = true;
        sheet.Range(3, 1, 3, columns).Merge().FirstCell().SetValue($"{metadata.ExamName} | {metadata.SubjectName} | {metadata.SemesterName}");
        sheet.Range(4, 1, 4, columns).Merge().FirstCell().SetValue($"Status: {metadata.ReleaseStatus} | Generated: {Local(metadata.GeneratedAt):yyyy-MM-dd HH:mm:ss} UTC+7 | Report ID: {metadata.ReportId}");
        sheet.Range(5, 1, 5, columns).Merge().FirstCell().SetValue("Filters: " + metadata.Filters);
        sheet.Range(5, 1, 5, columns).Style.Alignment.WrapText = true;
        sheet.Row(5).Height = 32;
        sheet.SheetView.FreezeRows(6);
        sheet.TabColor = XLColor.FromHtml("#087E8B");
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.PaperSize = XLPaperSize.A3Paper;
        sheet.PageSetup.PagesWide = 1;
        sheet.PageSetup.PagesTall = 0;
        sheet.PageSetup.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
        sheet.PageSetup.Footer.Left.AddText("LearnAble | " + metadata.ReleaseStatus);
    }
    private static DateTime Local(DateTimeOffset value) => value.ToOffset(TimeSpan.FromHours(7)).DateTime;
    private static void Cell(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null: break;
            case DateTimeOffset date:
                cell.Value = Local(date);
                cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
                break;
            case int number: cell.Value = number; break;
            case long number: cell.Value = number; break;
            case decimal number: cell.Value = (double)number; cell.Style.NumberFormat.Format = "0.00"; break;
            case bool boolean: cell.Value = boolean ? "Yes" : "No"; break;
            default:
                // SetValue writes text, not a formula, even when untrusted names/reasons start with '='.
                cell.SetValue(Convert.ToString(value, English) ?? "");
                break;
        }
    }
    private static void Header(IXLRange range)
    {
        range.Style.Fill.BackgroundColor = XLColor.FromHtml("#087E8B");
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Font.Bold = true;
        range.Style.Alignment.WrapText = true;
    }
    private static void Table(IXLWorksheet sheet, string title, ExamReportMetadataDto metadata, string[] headers,
        IReadOnlyList<object?[]> rows, string note)
    {
        Banner(sheet, title, metadata, headers.Length);
        for (var column = 0; column < headers.Length; column++) { sheet.Cell(6, column + 1).SetValue(headers[column]); }
        for (var row = 0; row < rows.Count; row++)
        {
            for (var column = 0; column < headers.Length; column++) { Cell(sheet.Cell(row + 7, column + 1), rows[row][column]); }
        }
        if (rows.Count > 0)
        {
            sheet.Range(6, 1, rows.Count + 6, headers.Length).CreateTable().Theme = XLTableTheme.TableStyleMedium2;
        }
        else { sheet.Range(6, 1, 6, headers.Length).SetAutoFilter(); }
        Header(sheet.Range(6, 1, 6, headers.Length));
        sheet.Row(6).Height = 34;
        sheet.Columns(1, headers.Length).Width = 22;
        sheet.Column(1).Width = 16;
        sheet.Column(2).Width = 28;
        for (var column = 0; column < headers.Length; column++)
        {
            if (headers[column].EndsWith("ID", StringComparison.Ordinal))
            {
                sheet.Column(column + 1).Width = 38;
            }
        }
        sheet.SheetView.FreezeColumns(2);
        var noteRow = rows.Count + 9;
        sheet.Range(noteRow, 1, noteRow + 1, headers.Length).Merge().FirstCell().SetValue(note);
        sheet.Range(noteRow, 1, noteRow + 1, headers.Length).Style.Alignment.WrapText = true;
        sheet.PageSetup.PrintAreas.Add(1, 1, noteRow + 1, headers.Length);
        sheet.PageSetup.SetRowsToRepeatAtTop(1, 6);
    }
    private static void Overview(IXLWorksheet sheet, ExamReportOverviewDto overview)
    {
        Banner(sheet, "EXAMINATION REPORT", overview.Metadata, 9);
        sheet.Column(1).Width = 35;
        sheet.Column(2).Width = 18;
        sheet.Column(3).Width = 3;
        sheet.Column(4).Width = 27;
        sheet.Columns(5, 9).Width = 16;
        sheet.Range("A7:I7").Merge().FirstCell().SetValue($"Raw pass threshold: {overview.Metadata.PassScore.ToString(English)} | Statistical scores: /10 | Blank statistics mean no eligible scores.");
        var metrics = Metrics(overview.Summary);
        sheet.Cell("A9").SetValue("Metric"); sheet.Cell("B9").SetValue("Value"); Header(sheet.Range("A9:B9"));
        for (var row = 0; row < metrics.Count; row++)
        {
            Cell(sheet.Cell(row + 10, 1), metrics[row][0]); Cell(sheet.Cell(row + 10, 2), metrics[row][1]);
            sheet.Row(row + 10).Height = 21;
            if (row is 18 or 19) { sheet.Cell(row + 10, 2).Style.NumberFormat.Format = "0.0%"; }
        }
        sheet.Cell("D9").SetValue("Score range /10"); sheet.Cell("E9").SetValue("Eligible attempts"); sheet.Range("F9:I9").Merge().FirstCell().SetValue("Distribution"); Header(sheet.Range("D9:I9"));
        var maximum = Math.Max(1, overview.Histogram.Max(bin => bin.Count));
        for (var index = 0; index < overview.Histogram.Count; index++)
        {
            var bin = overview.Histogram[index];
            sheet.Cell(10 + index, 4).SetValue(bin.Label); sheet.Cell(10 + index, 5).SetValue(bin.Count);
            sheet.Range(10 + index, 6, 10 + index, 9).Merge().FirstCell().SetValue(new string('█', (int)Math.Round(bin.Count * 25d / maximum)));
            sheet.Range(10 + index, 6, 10 + index, 9).Style.Font.FontColor = XLColor.FromHtml("#087E8B");
        }
        sheet.Range("D17:I19").Merge().FirstCell().SetValue("Only submitted, fully graded and reviewed attempts with confirmed essay marking and integrity None/Dismissed enter score statistics. Absence and invalidation are not zero scores. Pass/fail uses RAW points; /10 is for presentation.");
        sheet.Range("D17:I19").Style.Alignment.WrapText = true;
        var nextRow = GroupTable(sheet, 21, "By room", overview.Rooms);
        nextRow = GroupTable(sheet, nextRow + 2, "By shift", overview.Shifts);
        var notes = Math.Max(43, nextRow + 2);
        sheet.Range(notes, 1, notes + 2, 9).Merge().FirstCell().SetValue("Counts can overlap: not-started attempts include absent enrollments. Distinct students and enrollments are different denominators. One attempt can have several reports and both Manual/System sources. Signal loss or missing video is not proof of misconduct. Source filters apply to reported events; pending review and signal recovery are separate states.");
        sheet.Range(notes, 1, notes + 2, 9).Style.Alignment.WrapText = true;
        sheet.PageSetup.PrintAreas.Add(1, 1, notes + 2, 9);
    }
    private static int GroupTable(IXLWorksheet sheet, int start, string title, IReadOnlyList<ExamReportGroupDto> groups)
    {
        var headers = new[] { title, "Registered", "Present", "Eligible", "Average /10", "Flagged" };
        for (var column = 0; column < headers.Length; column++) { sheet.Cell(start, column + 4).SetValue(headers[column]); }
        Header(sheet.Range(start, 4, start, 9));
        for (var index = 0; index < groups.Count; index++)
        {
            var group = groups[index];
            var values = new object?[] { group.Name, group.Registered, group.Present, group.EligibleScores, group.AverageScore, group.FlaggedAttempts };
            for (var column = 0; column < values.Length; column++) { Cell(sheet.Cell(start + 1 + index, 4 + column), values[column]); }
        }
        return start + groups.Count + 1;
    }
    private static byte[] Csv(ExamReportDocument document, string section)
    {
        var metadata = document.Overview.Metadata;
        var output = new StringBuilder();
        void Row(IEnumerable<object?> values) => output.AppendLine(string.Join(",", values.Select(CsvCell)));
        Row(new object?[] { "Report ID", metadata.ReportId });
        Row(new object?[] { "Exam", metadata.ExamName });
        Row(new object?[] { "Release status", metadata.ReleaseStatus });
        Row(new object?[] { "Generated at (UTC+7)", metadata.GeneratedAt });
        Row(new object?[] { "Filters", metadata.Filters });
        Row(Array.Empty<object?>());
        if (section == "students")
        {
            Row(StudentHeaders);
            foreach (var row in document.Students) { Row(StudentValues(row)); }
        }
        else if (section == "incidents")
        {
            Row(IncidentHeaders);
            foreach (var row in document.Incidents) { Row(IncidentValues(row)); }
        }
        else
        {
            Row(new[] { "Metric", "Value" });
            foreach (var row in Metrics(document.Overview.Summary)) { Row(row); }
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(output.ToString())).ToArray();
    }
    private static string CsvCell(object? value)
    {
        var text = value switch
        {
            null => "",
            DateTimeOffset date => date.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd HH:mm:ss zzz", English),
            bool boolean => boolean ? "Yes" : "No",
            _ => Convert.ToString(value, English) ?? ""
        };
        if (value is string && (text.StartsWith('\t') || text.StartsWith('\r') || text.StartsWith('\n') ||
            (text.TrimStart().Length > 0 && "=+-@".Contains(text.TrimStart()[0]))))
        {
            text = "'" + text;
        }
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
