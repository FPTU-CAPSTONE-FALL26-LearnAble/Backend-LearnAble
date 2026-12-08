using System.Text;
using ClosedXML.Excel;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class ExamReportTests
{
    private static readonly Guid ExamId = Guid.NewGuid();
    private static readonly Guid ScheduleId = Guid.NewGuid();
    private static readonly Guid ShiftId = Guid.NewGuid();
    private static readonly Guid RoomId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 2, 50, 0, TimeSpan.Zero);
    private static ExamReportStudentData Student(int number, decimal? score = 7, decimal maximum = 10,
        string integrity = "None", bool essay = false, string? attendance = "Present", bool hasAttempt = true, string attempt = "Submitted")
    {
        return new(Guid.NewGuid(), Guid.NewGuid(), $"SV{number:000}", $"Student {number:00}", ScheduleId, ShiftId, "Morning shift", RoomId, "A101", $"{number:00}",
            1, attendance, attendance == "Absent" ? null : Now.AddHours(-2), null, hasAttempt ? Guid.NewGuid() : null,
            hasAttempt ? attempt : null, hasAttempt ? Now.AddHours(-1) : null, hasAttempt && attempt == "Submitted" ? Now.AddMinutes(-10) : null,
            hasAttempt ? Now.AddMinutes(10) : null, hasAttempt && attempt == "Submitted" ? "Student" : null,
            score, hasAttempt ? maximum : null, score.HasValue ? "Complete" : null, score.HasValue ? Now : null,
            essay, null, null, null, integrity,
            integrity is "Dismissed" or "Invalidated" ? Guid.Parse("00000000-0000-0000-0000-000000000001") : null,
            integrity is "Dismissed" or "Invalidated" ? Now : null,
            integrity is "Dismissed" or "Invalidated" ? "Evidence reviewed by the Examiner." : null);
    }
    private static ExamReportData Dataset(List<ExamReportStudentData> students, List<ExamReportIncidentData>? incidents = null)
    {
        return new(new(ExamId, "Database Fundamentals Final Exam", "Database Fundamentals", "Fall 2026", 5),
            new() { new(ScheduleId, ShiftId, "Morning shift", RoomId, "A101", null) }, students, incidents ?? new());
    }

    [Fact]
    public void ReleasedAbsenceAndNotStartedReceiveZeroWithoutCreatingAttempts()
    {
        var absent = Student(1, null, attendance: "Absent", hasAttempt: false);
        var notStarted = Student(2, null, attendance: "Present", hasAttempt: false);
        var pending = ExamReportService.Build(Dataset(new() { absent, notStarted }), new(), Now);
        Assert.All(pending.Students, row => Assert.Null(row.TotalScore));

        var data = Dataset(new() { absent, notStarted });
        data.Schedules[0] = data.Schedules[0] with { ReleasedAt = Now };
        var released = ExamReportService.Build(data, new(), Now);
        Assert.Equal(new[] { "Absent", "NotStarted" }, released.Students.Select(row => row.ParticipationStatus));
        Assert.All(released.Students, row =>
        {
            Assert.Null(row.AttemptId);
            Assert.Equal(0m, row.TotalScore);
            Assert.Equal(0m, row.NormalizedScore);
            Assert.True(row.ScoreEligible);
            Assert.False(row.Passed);
        });
        Assert.Equal(2, released.Overview.Summary.EligibleScores);
        Assert.Equal(0m, released.Overview.Summary.AverageScore);
    }
    private static ExamReportIncidentData Incident(ExamReportStudentData student, string source, int number = 1)
    {
        return new(Guid.NewGuid(), student.AttemptId!.Value, source, source == "Manual" ? "Invigilator 01" : null,
            source == "Manual" ? "Lecturer" : null, source == "System" ? "APP_SIGNAL_LOST" : null,
            "Signal interruption requires evidence review; not a misconduct conclusion.", "Suspected", Now.AddMinutes(-number), 1000,
            source == "System" ? Now.AddMinutes(-4) : null, source == "System" ? Now.AddMinutes(-2) : null,
            source == "System" ? Now.AddMinutes(-1) : null, null, "NoRecording", false);
    }

    [Fact]
    public void StatisticsExcludeAbsenceInvalidationPendingAndUnconfirmedMarking()
    {
        var rows = new List<ExamReportStudentData> {
            Student(1, 6, 20), Student(2, 4), Student(3, null, attendance: "Absent", hasAttempt: false),
            Student(4, 9, integrity: "Invalidated"), Student(5, 8, integrity: "PendingReview"), Student(6, 8, essay: true),
            Student(7, 0), Student(8, 10), Student(9, 8) with { ReviewedAt = null }, Student(10, null, attempt: "Active")
        };
        var events = new List<ExamReportIncidentData> { Incident(rows[4], "System"), Incident(rows[4], "System", 2), Incident(rows[3], "Manual") };
        var report = ExamReportService.Build(Dataset(rows, events), new(), Now);
        var summary = report.Overview.Summary;
        Assert.Equal(10, summary.Registered);
        Assert.Equal(4, summary.EligibleScores);
        Assert.Equal(4.25m, summary.AverageScore);
        Assert.Equal(3.5m, summary.MedianScore);
        Assert.Equal(0, summary.MinimumScore);
        Assert.Equal(2, summary.Passed);
        Assert.Equal(2, summary.Failed);
        Assert.Equal(2, summary.FlaggedAttempts);
        Assert.Equal(3, summary.ReportCount);
        Assert.Equal(4, report.Overview.Histogram.Sum(bin => bin.Count));
        Assert.True(report.Students[0].Passed); // Raw 6 >= 5, even though its normalized score is only 3/10.
        Assert.Equal(3m, report.Students[0].NormalizedScore);
        Assert.Null(report.Students[2].Passed);
        var filtered = ExamReportService.Build(Dataset(rows, events), new(Source: "System"), Now);
        Assert.Single(filtered.Students);
        Assert.Equal(2, filtered.Incidents.Count);
        Assert.Null(filtered.Overview.Summary.AverageScore);
        Assert.Null(filtered.Overview.Summary.PassRate);
    }

    [Fact]
    public void EmptyReportHasNullStatisticsAndValidEnglishWorkbook()
    {
        var report = ExamReportService.Build(Dataset(new()), new(), Now);
        Assert.Null(report.Overview.Summary.ParticipationRate);
        Assert.Null(report.Overview.Summary.MedianScore);
        Assert.All(report.Overview.Histogram, bin => Assert.Equal(0, bin.Count));
        using var workbook = new XLWorkbook(new MemoryStream(new ExamReportFileWriter().Create(report, "xlsx", "students").Content));
        Assert.Equal(new[] { "Overview", "Student Results", "Incidents and Reviews" }, workbook.Worksheets.Select(sheet => sheet.Name));
        Assert.Equal("Student code", workbook.Worksheet("Student Results").Cell(6, 1).GetString());
    }

    [Fact]
    public void EnglishExportsPreserveTextAndNeutralizeSpreadsheetInjection()
    {
        var student = Student(1) with { StudentName = "=HYPERLINK(\"https://invalid.example\")" };
        var report = ExamReportService.Build(Dataset(new() { student }, new() { Incident(student, "Manual") }), new(), Now);
        var writer = new ExamReportFileWriter();
        var file = writer.Create(report, "xlsx", "students");
        using var workbook = new XLWorkbook(new MemoryStream(file.Content));
        var cell = workbook.Worksheet("Student Results").Cell(7, 2);
        Assert.False(cell.HasFormula);
        Assert.Equal(student.StudentName, cell.GetString());
        Assert.Equal(student.CheckedInAt!.Value.ToOffset(TimeSpan.FromHours(7)).DateTime,
            workbook.Worksheet("Student Results").Cell(7, 13).GetDateTime());
        Assert.Equal("Yes", workbook.Worksheet("Student Results").Cell(7, 23).GetString());
        var csv = writer.Create(report, "csv", "students").Content;
        Assert.Equal(new byte[] { 239, 187, 191 }, csv.Take(3));
        var text = Encoding.UTF8.GetString(csv);
        Assert.Contains("\"'=HYPERLINK", text);
        Assert.Contains("\"Student code\"", text);
        Assert.Contains("\"Release status\",\"Provisional\"", text);
    }

    [Fact]
    public void CreateEnglishSampleUsingProductionExporter()
    {
        var scores = new decimal[] { 8.5m, 7, 9, 6, 4, 5.5m, 8, 3, 6.5m, 7.5m, 4.5m, 9.5m, 5, 6 };
        var students = Enumerable.Range(1, 24).Select(index => Student(index, index <= 14 ? scores[index - 1] : null,
            integrity: index is 15 or 16 ? "PendingReview" : index is 18 or 19 ? "Invalidated" : index == 3 ? "Dismissed" : "None",
            attendance: index is 20 or 21 or 22 ? "Absent" : "Present", hasAttempt: index is not (20 or 21 or 22 or 23),
            attempt: index == 24 ? "Active" : index == 18 ? "Cancelled" : "Submitted")).ToList();
        var roomIds = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        var shiftIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var scheduleIds = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        students = students.Select((student, index) =>
        {
            var room = (index < 12 ? 0 : 2) + index % 2;
            return student with
            {
                RoomId = roomIds[room],
                RoomName = new[] { "A101", "A102", "B201", "B202" }[room],
                ShiftId = shiftIds[room / 2],
                ShiftName = $"Shift {room / 2 + 1}",
                ScheduleId = scheduleIds[room],
                GradingStatus = index == 16 ? "NeedsManual" : student.GradingStatus
            };
        }).ToList();
        var incidents = new List<ExamReportIncidentData>();
        foreach (var number in new[] { 3, 15, 16, 18, 19 })
        {
            incidents.Add(Incident(students[number - 1], number is 18 or 19 ? "Manual" : "System"));
            if (number is 3 or 16 or 19) { incidents.Add(Incident(students[number - 1], number == 19 ? "System" : "Manual", 2)); }
        }
        var sample = Dataset(students, incidents) with
        {
            Schedules = Enumerable.Range(0, 4).Select(index =>
            new ExamReportSchedule(scheduleIds[index], shiftIds[index / 2], $"Shift {index / 2 + 1}", roomIds[index],
                new[] { "A101", "A102", "B201", "B202" }[index], null)).ToList()
        };
        var report = ExamReportService.Build(sample, new(), Now);
        Assert.Equal(14, report.Overview.Summary.EligibleScores);
        Assert.Equal(5, report.Overview.Summary.FlaggedAttempts);
        Assert.Equal(8, report.Overview.Summary.ReportCount);
        var file = new ExamReportFileWriter().Create(report, "xlsx", "students");
        using var workbook = new XLWorkbook(new MemoryStream(file.Content));
        Assert.Equal(24, workbook.Worksheet("Student Results").Tables.Single().DataRange.RowCount());
        var samplePath = Environment.GetEnvironmentVariable("LEARNABLE_REPORT_SAMPLE_PATH");
        if (!string.IsNullOrEmpty(samplePath)) { File.WriteAllBytes(samplePath, file.Content); }
    }
}
