using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams.Import;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamStudentImportApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;

    public ExamStudentImportApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    internal async Task<HttpResponseMessage> Send(AppUser actor, Guid examId, byte[]? bytes = null, string fileName = "students.xlsx")
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        using var request = new HttpRequestMessage(bytes is null ? HttpMethod.Get : HttpMethod.Post,
            $"/api/v1/examsubjects/{examId}/student-import/" + (bytes is null ? "template" : "validate"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (bytes is not null)
        {
            var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(bytes), "file", fileName);
            request.Content = form;
        }
        return await _client.SendAsync(request);
    }

    internal static byte[] Workbook(Action<IXLWorksheet> populate)
    {
        return ExamStudentImportWorkbookTests.Fill(new ExamStudentImportWorkbook().CreateTemplate().Content, populate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Validate_Accepts_Office_Metadata_And_Still_Rejects_A_Vba_Project(bool macroCapableDeclaration)
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        var bytes = Workbook(sheet => sheet.Cell(2, 1).Value = scenario.Students[0].UserCode);
        bytes = ExamImportOfficeMetadataTests.AddOfficeMetadata(bytes, macroCapableDeclaration);
        using var accepted = await Send(scenario.Examiner, scenario.Request.ExamSubjectId, bytes);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var data = await ExamGradingApiTests.Data(accepted);
        Assert.True(data.GetProperty("canContinue").GetBoolean());
        Assert.Equal(1, data.GetProperty("validRows").GetInt32());
        var unsafeBytes = ExamImportOfficeMetadataTests.ChangeArchive(bytes, archive =>
        {
            using var part = archive.CreateEntry("xl/vbaProject.bin").Open();
            part.Write(new byte[] { 1, 2, 3 });
        });
        using var rejected = await Send(scenario.Examiner, scenario.Request.ExamSubjectId, unsafeBytes);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task Template_Validate_And_Use_Resolved_List_In_Bulk_Without_Import_Writes()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        var download = await Send(scenario.Examiner, scenario.Request.ExamSubjectId);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.True(download.Headers.CacheControl?.NoStore);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", download.Content.Headers.ContentType!.MediaType);
        var bytes = ExamStudentImportWorkbookTests.Fill(await download.Content.ReadAsByteArrayAsync(), sheet =>
        {
            for (var index = 0; index < scenario.Students.Count; index++)
            {
                sheet.Cell(index + 2, 1).Value = " " + scenario.Students[index].UserCode.ToLowerInvariant() + " ";
                sheet.Cell(index + 2, 2).Value = 15;
                sheet.Cell(index + 2, 3).Value = "Approved extra time";
            }
        });
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        // PostgreSQL fixtures share a DB: compare only this scenario's records so another
        // test closing a different room cannot make this read-only validation assertion fail.
        var userIds = scenario.Students.Concat(scenario.Lecturers).Select(user => user.UserId).Append(scenario.Examiner.UserId).ToList();
        async Task<(int Users, int Schedules, int Enrollments, int Audits)> Counts() => (
            await db.AppUsers.CountAsync(user => userIds.Contains(user.UserId)),
            await db.ExamSchedules.CountAsync(schedule => schedule.ExamSubjectId == scenario.Request.ExamSubjectId),
            await db.ExamEnrollments.CountAsync(enrollment => enrollment.ExamSchedule.ExamSubjectId == scenario.Request.ExamSubjectId),
            await db.AuditLogs.CountAsync(audit => audit.ActorId == scenario.Examiner.UserId));
        var before = await Counts();
        var data = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId, bytes));
        Assert.True(data.GetProperty("canContinue").GetBoolean(), data.ToString());
        Assert.Equal(5, data.GetProperty("validRows").GetInt32());
        Assert.Equal(64, data.GetProperty("fileSha256").GetString()!.Length);
        Assert.Equal(before, await Counts());
        var students = data.GetProperty("rows").EnumerateArray().Select(row => new ExamEnrollmentSelection(
            row.GetProperty("studentId").GetGuid(), row.GetProperty("extraTimeMinutes").GetInt32(), row.GetProperty("accommodationNotes").GetString())).ToList();
        var request = scenario.Request with { Students = students };
        var preview = await ExamGradingApiTests.Data(await bulk.Send("/preview", scenario.Examiner, request));
        Assert.True(preview.GetProperty("isValid").GetBoolean(), preview.ToString());
        await ExamGradingApiTests.Data(await bulk.Send("", scenario.Examiner,
            ExamScheduleBulkApiTests.Creation(request, preview.GetProperty("planHash").GetString()!)));
        Assert.Equal(5, await db.ExamEnrollments.CountAsync(enrollment => enrollment.ExamSchedule.ExamSubjectId == request.ExamSubjectId));
    }

    [Fact]
    public async Task Duplicate_Missing_Inactive_Profile_And_Enrollment_Errors_Are_Reported_Per_Row()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        (await db.AppUsers.SingleAsync(user => user.UserId == scenario.Students[1].UserId)).Status = UserStatus.Inactive;
        db.StudentProfiles.Remove(await db.StudentProfiles.SingleAsync(profile => profile.UserId == scenario.Students[2].UserId));
        (await db.StudentProfiles.SingleAsync(profile => profile.UserId == scenario.Students[3].UserId)).EnrollmentStatus = EnrollmentStatus.Reserved;
        await db.SaveChangesAsync();
        var codes = new[] { scenario.Students[0].UserCode, scenario.Students[0].UserCode.ToUpperInvariant(),
            scenario.Students[1].UserCode, scenario.Students[2].UserCode, scenario.Students[3].UserCode,
            scenario.Lecturers[0].UserCode, "NOT-FOUND", scenario.Students[4].UserCode };
        var bytes = Workbook(sheet =>
        {
            for (var index = 0; index < codes.Length; index++) sheet.Cell(index + 2, 1).Value = codes[index];
            sheet.Cell(9, 2).Value = -1;
        });
        var data = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId, bytes));
        Assert.False(data.GetProperty("canContinue").GetBoolean());
        Assert.Equal(8, data.GetProperty("invalidRows").GetInt32());
        var errors = data.GetProperty("errors").EnumerateArray().ToList();
        foreach (var code in new[] { "DUPLICATE_STUDENT", "STUDENT_INACTIVE", "STUDENT_PROFILE_MISSING", "STUDENT_NOT_STUDYING", "NOT_STUDENT", "STUDENT_NOT_FOUND", "INVALID_EXTRA_TIME" })
            Assert.Contains(errors, issue => issue.GetProperty("code").GetString() == code);
        Assert.Equal(2, errors.Count(issue => issue.GetProperty("code").GetString() == "DUPLICATE_STUDENT"));
        Assert.All(data.GetProperty("rows").EnumerateArray(), row => Assert.True(!row.TryGetProperty("studentId", out var id) || id.ValueKind == JsonValueKind.Null));
    }

    [Fact]
    public async Task Foreign_School_Codes_Do_Not_Resolve_And_Foreign_Exam_Is_Hidden()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var school = await db.Universities.FirstAsync(school => school.UniversityId != scenario.Examiner.UniversityId);
        var foreign = new AppUser { UniversityId = school.UniversityId, Role = UserRole.Student, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com", FullName = "FOREIGN SECRET" };
        db.Add(foreign);
        await db.SaveChangesAsync();
        var data = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId,
            Workbook(sheet => sheet.Cell(2, 1).Value = foreign.UserCode)));
        Assert.Contains(data.GetProperty("errors").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "STUDENT_NOT_FOUND");
        Assert.DoesNotContain("FOREIGN SECRET", data.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(scenario.Examiner, Guid.NewGuid())).StatusCode);
        var otherExaminer = new AppUser { UniversityId = school.UniversityId, Role = UserRole.Examiner,
            UserCode = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com" };
        db.Add(otherExaminer);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(otherExaminer, scenario.Request.ExamSubjectId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(otherExaminer, scenario.Request.ExamSubjectId, Workbook(sheet => sheet.Cell(2, 1).Value = foreign.UserCode))).StatusCode);
    }

    [Fact]
    public async Task Only_Examiner_Or_Practice_Owner_Can_Import_And_Archived_Exam_Is_Rejected()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        var bytes = Workbook(sheet => sheet.Cell(2, 1).Value = scenario.Students[0].UserCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        foreach (var role in new[] { UserRole.Student, UserRole.Lecturer, UserRole.Staff, UserRole.Admin })
        {
            var actor = new AppUser { UniversityId = scenario.Examiner.UniversityId, Role = role,
                UserCode = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com" };
            db.Add(actor);
            await db.SaveChangesAsync();
            var expected = role == UserRole.Lecturer ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
            Assert.Equal(expected, (await Send(actor, scenario.Request.ExamSubjectId)).StatusCode);
            Assert.Equal(expected, (await Send(actor, scenario.Request.ExamSubjectId, bytes)).StatusCode);
        }
        var exam = await db.ExamSubjects.SingleAsync(exam => exam.ExamSubjectId == scenario.Request.ExamSubjectId);
        exam.Status = ExamSubjectStatus.Archived;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(scenario.Examiner, exam.ExamSubjectId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(scenario.Examiner, exam.ExamSubjectId, bytes)).StatusCode);
    }

    [Fact]
    public async Task Student_Deactivated_After_Validation_Is_Rejected_By_Bulk_Create()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        var bytes = Workbook(sheet =>
        {
            for (var index = 0; index < scenario.Students.Count; index++) sheet.Cell(index + 2, 1).Value = scenario.Students[index].UserCode;
        });
        var data = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId, bytes));
        Assert.True(data.GetProperty("canContinue").GetBoolean());
        var plan = await ExamGradingApiTests.Data(await bulk.Send("/preview", scenario.Examiner, scenario.Request));
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        (await db.AppUsers.SingleAsync(user => user.UserId == scenario.Students[0].UserId)).Status = UserStatus.Inactive;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await bulk.Send("", scenario.Examiner,
            ExamScheduleBulkApiTests.Creation(scenario.Request, plan.GetProperty("planHash").GetString()!))).StatusCode);
        Assert.False(await db.ExamSchedules.AnyAsync(schedule => schedule.ExamSubjectId == scenario.Request.ExamSubjectId));
    }

    [Fact]
    public async Task Case_Insensitive_Ambiguity_Is_Rejected_Instead_Of_Selecting_An_Arbitrary_Account()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var code = "case-" + Guid.NewGuid().ToString("N")[..8];
        foreach (var value in new[] { code, code.ToUpperInvariant() })
        {
            db.AppUsers.Add(new AppUser { UniversityId = scenario.Examiner.UniversityId, UserCode = value,
                Email = $"{Guid.NewGuid():N}@example.com", Role = UserRole.Student });
        }
        await db.SaveChangesAsync();
        var data = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId,
            Workbook(sheet => sheet.Cell(2, 1).Value = code)));
        Assert.False(data.GetProperty("canContinue").GetBoolean());
        Assert.Contains(data.GetProperty("errors").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "AMBIGUOUS_STUDENT_CODE");
    }

    [Fact]
    public async Task File_And_Layout_Errors_Return_Actionable_Responses()
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario.Examiner, scenario.Request.ExamSubjectId, [])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario.Examiner, scenario.Request.ExamSubjectId, [1, 2, 3])).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Send(scenario.Examiner, scenario.Request.ExamSubjectId,
            new byte[ExamStudentImportWorkbook.MaximumFileBytes + 1])).StatusCode);
        var invalid = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId,
            Workbook(sheet => sheet.Cell(1, 1).Value = "Student ID")));
        Assert.False(invalid.GetProperty("canContinue").GetBoolean());
        Assert.Contains(invalid.GetProperty("errors").EnumerateArray(), issue => issue.GetProperty("code").GetString() == "INVALID_HEADER");
    }

    internal async Task Validate_Large_List(int count)
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var scenario = await bulk.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var profile = await db.StudentProfiles.FirstAsync(profile => profile.UserId == scenario.Students[0].UserId);
        var prefix = Guid.NewGuid().ToString("N")[..8];
        var codes = new List<string>();
        for (var index = 0; index < count; index++)
        {
            var user = new AppUser { UniversityId = scenario.Examiner.UniversityId, UserCode = prefix + index.ToString("D5"),
                Email = $"{prefix}{index}@example.com", FullName = "Student " + index, Role = UserRole.Student };
            db.AddRange(user, new StudentProfile { UserId = user.UserId, MajorId = profile.MajorId, CurriculumId = profile.CurriculumId,
                IntakeYear = profile.IntakeYear });
            codes.Add(user.UserCode);
        }
        await db.SaveChangesAsync();
        var bytes = Workbook(sheet =>
        {
            for (var index = 0; index < codes.Count; index++) sheet.Cell(index + 2, 1).Value = codes[index];
        });
        var data = await ExamGradingApiTests.Data(await Send(scenario.Examiner, scenario.Request.ExamSubjectId, bytes));
        Assert.True(data.GetProperty("canContinue").GetBoolean(), data.ToString());
        Assert.Equal(count, data.GetProperty("validRows").GetInt32());
        Assert.Equal(count, data.GetProperty("rows").GetArrayLength());
        Assert.False(await db.ExamEnrollments.AnyAsync(enrollment => enrollment.ExamSchedule.ExamSubjectId == scenario.Request.ExamSubjectId));
    }

    [Theory]
    [InlineData(1200)]
    [InlineData(10000)]
    public Task One_File_Resolves_All_Students_With_Batched_Lookups(int count) => Validate_Large_List(count);

    public void Dispose() => _client.Dispose();
}
