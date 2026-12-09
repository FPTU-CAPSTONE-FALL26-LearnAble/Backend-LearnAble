using System.Net;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class ExamReportApiTests
{
    [Fact]
    public Task ReportsAndEnglishDownloadsWorkInMemory() => RunAsync(null);

    [PostgresExamFact]
    public async Task ReportsAndEnglishDownloadsWorkOnPostgres()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("127.0.0.1", settings.Host);
        Assert.StartsWith("learnable_exam_check_", settings.Database);
        await RunAsync(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options);
    }

    private static async Task RunAsync(DbContextOptions<LearnAbleDbContext>? options)
    {
        using var factory = options is null ? new AudioApiFactory() : new AudioApiFactory(options);
        using var helper = new ExamIntegrityApiTests(factory);
        var scenario = await helper.Setup();
        Guid examId;
        await using (var database = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            examId = (await database.ExamSchedules.FindAsync(scenario.ScheduleId))!.ExamSubjectId;
            var secondStudent = await database.StudentProfiles.FirstAsync(student => student.AppUser.UniversityId == scenario.Examiner.UniversityId && student.UserId != scenario.Student.UserId);
            var extra = new ExamEnrollment { ExamScheduleId = scenario.ScheduleId, StudentId = secondStudent.UserId };
            database.Add(extra);
            await database.SaveChangesAsync();
            var repository = new ExamReportRepository(database);
            await Assert.ThrowsAsync<ExamReportLimitException>(() => repository.LoadAsync(examId, scenario.Examiner.UniversityId!.Value, new(null, null, null), 1, 100, default));
            var filtered = await repository.LoadAsync(examId, scenario.Examiner.UniversityId!.Value,
                new ExamReportScope(null, null, null, AttemptStatus: "Submitted"), 1, 100, default);
            Assert.Single(filtered!.Students);
            extra.Status = ExamEnrollmentStatus.Cancelled;
            await database.SaveChangesAsync();
            Assert.Null(await repository.LoadAsync(examId, Guid.NewGuid(), new(null, null, null), 10, 100, default));
        }
        var path = $"/exam-subjects/{examId}/report";
        var overview = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, path, scenario.Examiner));
        Assert.Equal(1, overview.GetProperty("summary").GetProperty("registered").GetInt32());
        Assert.Equal(JsonValueKind.Null, overview.GetProperty("summary").GetProperty("averageScore").ValueKind);
        Assert.Equal(HttpStatusCode.Forbidden, (await helper.Api.Send(HttpMethod.Get, path, scenario.Lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await helper.Api.Send(HttpMethod.Get, path + "/export", scenario.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await helper.Api.Send(HttpMethod.Get, $"/exam-subjects/{Guid.NewGuid()}/report", scenario.Examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await helper.Api.Send(HttpMethod.Get, path + "/students?page=0", scenario.Examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await helper.Api.Send(HttpMethod.Get, path + "/export?format=pdf", scenario.Examiner)).StatusCode);
        var report = await helper.Report(scenario);
        await ExamGradingApiTests.Data(report);
        var incidents = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, path + "/incidents?source=Manual", scenario.Examiner));
        Assert.Single(incidents.GetProperty("incidents").GetProperty("items").EnumerateArray());
        var noSystem = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, path + "?source=System", scenario.Examiner));
        Assert.Equal(0, noSystem.GetProperty("summary").GetProperty("registered").GetInt32());
        await ExamGradingApiTests.Data(await helper.Resolve(scenario, ExamGradingApiTests.Tag(report), "Dismissed"));
        await helper.Api.Grade(scenario);
        await helper.Api.Assign(scenario);
        await helper.Api.ScoreEssay(scenario);
        await helper.Api.Review(scenario);
        overview = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, path, scenario.Examiner));
        Assert.Equal("Provisional", overview.GetProperty("metadata").GetProperty("releaseStatus").GetString());
        Assert.Equal(1, overview.GetProperty("summary").GetProperty("eligibleScores").GetInt32());
        var studentPage = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, path + "/students?pageSize=1", scenario.Examiner));
        var row = Assert.Single(studentPage.GetProperty("students").GetProperty("items").EnumerateArray());
        var file = await helper.Api.Send(HttpMethod.Get, path + "/export?format=xlsx&pageSize=1", scenario.Examiner);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.Content.Headers.ContentType!.MediaType);
        using (var workbook = new XLWorkbook(new MemoryStream(await file.Content.ReadAsByteArrayAsync())))
        {
            Assert.Equal(new[] { "Overview", "Student Results", "Incidents and Reviews" }, workbook.Worksheets.Select(sheet => sheet.Name));
            Assert.Single(workbook.Worksheet("Student Results").Tables.Single().DataRange.Rows());
            Assert.Equal((double)row.GetProperty("totalScore").GetDecimal(), workbook.Worksheet("Student Results").Cell(7, 20).GetDouble());
            Assert.Equal("Dismissed", workbook.Worksheet("Incidents and Reviews").Cell(7, 21).GetString());
        }
        var ready = await helper.Api.Send(HttpMethod.Get, $"/examschedules/{scenario.ScheduleId}/results", scenario.Examiner);
        await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Post, $"/examschedules/{scenario.ScheduleId}/results/release", scenario.Examiner,
            etag: ExamGradingApiTests.Tag(ready)));
        overview = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, path, scenario.Examiner));
        Assert.Equal("Released", overview.GetProperty("metadata").GetProperty("releaseStatus").GetString());
        var csv = await helper.Api.Send(HttpMethod.Get, path + "/export?format=csv&section=incidents", scenario.Examiner);
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Contains("\"Release status\",\"Released\"", Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync()));
        await using var verification = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.Equal(2, await verification.AuditLogs.CountAsync(audit => audit.EntityId == examId && audit.Action == "ExportExamReport" && audit.ActorId == scenario.Examiner.UserId));
    }
}
