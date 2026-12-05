using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImportApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private sealed record Scenario(AppUser Actor, Subject Subject, Topic Topic, Topic OtherTopic);

    private async Task<Scenario> SetupAsync(UserRole role = UserRole.Lecturer)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var university = await db.Universities.FirstAsync();
        var actor = new AppUser
        {
            UniversityId = university.UniversityId, Role = role, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..16], Email = $"{Guid.NewGuid():N}@example.com", FullName = "Importer"
        };
        var subject = new Subject { UniversityId = university.UniversityId, SubjectCode = Guid.NewGuid().ToString("N")[..12], SubjectNameEn = "Database Systems" };
        // Names/codes may collide; template labels must still be unique.
        var topic = new Topic { SubjectId = subject.SubjectId, TopicName = "Transactions" };
        var other = new Topic { SubjectId = subject.SubjectId, TopicName = "Transactions" };
        db.AddRange(actor, subject, topic, other);
        await db.SaveChangesAsync();
        return new Scenario(actor, subject, topic, other);
    }

    private static string PathFor(Scenario scenario) => $"/api/v1/subjects/{scenario.Subject.SubjectId}/questions/import";

    private Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser? actor, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        if (actor is not null)
        {
            var jwt = new JwtService(Options.Create(new JwtSettings
            {
                Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60
            }));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
                jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        }
        return _client.SendAsync(request);
    }

    private static MultipartFormDataContent Form(byte[] bytes, JsonElement? preview = null, bool acknowledge = false, string? fingerprint = null)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "questions.xlsx");
        if (preview is { } result)
        {
            content.Add(new StringContent(result.GetProperty("fileSha256").GetString()!), "expectedFileSha256");
            content.Add(new StringContent(acknowledge.ToString()), "acknowledgeWarnings");
            if (acknowledge)
            {
                content.Add(new StringContent(fingerprint ?? result.GetProperty("warningFingerprint").GetString()!), "expectedWarningFingerprint");
            }
        }
        return content;
    }

    private async Task<byte[]> Download(Scenario scenario)
    {
        using var response = await Send(HttpMethod.Get, PathFor(scenario) + "/template", scenario.Actor);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("data");
    }

    [Fact]
    public async Task Download_Validate_Import_Three_Types_Stores_Atomic_Draft_Aggregates()
    {
        var scenario = await SetupAsync();
        var template = await Download(scenario);
        var bytes = QuestionImportWorkbookTests.FillExamples(template);
        using var before = new LearnAbleDbContext(factory.DatabaseOptions);
        var count = await before.Questions.CountAsync();
        using var validation = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes));
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        var preview = await Data(validation);
        Assert.True(preview.GetProperty("canImport").GetBoolean());
        Assert.Equal(3, preview.GetProperty("validRows").GetInt32());
        Assert.Equal(count, await before.Questions.CountAsync());
        // Adding an unrelated catalog entry must not renumber existing dropdown labels.
        before.ExamTypes.Add(new ExamType { UniversityId = scenario.Subject.UniversityId, Code = "000-" + Guid.NewGuid().ToString("N"), Name = "Unrelated type" });
        await before.SaveChangesAsync();
        using var result = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview));
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var body = await Data(result);
        Assert.Equal(3, body.GetProperty("importedQuestions").GetInt32());
        Assert.Equal(8, body.GetProperty("importedOptions").GetInt32());
        var ids = body.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("questionId").GetGuid()).ToArray();
        var questions = await before.Questions.Include(q => q.Options).Where(q => ids.Contains(q.QuestionId)).ToListAsync();
        Assert.All(questions, question =>
        {
            Assert.Equal(scenario.Actor.UserId, question.CreatedBy);
            Assert.Equal(UserRole.Lecturer, question.CreatorRole);
            Assert.Equal(QuestionStatus.Draft, question.Status);
            Assert.All(question.Options, option => Assert.Equal(question.QuestionId, option.QuestionId));
        });
        var essay = Assert.Single(questions, q => q.QuestionType == QuestionType.Essay);
        Assert.Empty(essay.Options);
        Assert.NotEmpty(essay.ReferenceAnswer!);
        Assert.NotEmpty(essay.GradingCriteria!);
        Assert.Equal(200, essay.MaxWords);
        Assert.Equal(count + 3, await before.Questions.CountAsync());
    }

    [Fact]
    public async Task Maximum_500_Question_Batch_Imports_With_Ordered_Options()
    {
        var scenario = await SetupAsync();
        var original = await Download(scenario);
        using var source = new MemoryStream(original);
        using var workbook = new XLWorkbook(source);
        var sheet = workbook.Worksheet("Questions");
        var example = workbook.Worksheet("Examples");
        var prefix = Guid.NewGuid().ToString("N");
        for (var row = 2; row <= 501; row++)
        {
            for (var column = 1; column <= 16; column++)
            {
                sheet.Cell(row, column).Value = example.Cell(2, column).Value;
            }
            sheet.Cell(row, 3).Value = $"{prefix} question {row}";
        }
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        var bytes = output.ToArray();
        var preview = await Data(await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes)));
        Assert.True(preview.GetProperty("canImport").GetBoolean());
        Assert.Equal(500, preview.GetProperty("validRows").GetInt32());
        using var response = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await Data(response);
        Assert.Equal(500, result.GetProperty("importedQuestions").GetInt32());
        Assert.Equal(2000, result.GetProperty("importedOptions").GetInt32());
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var ids = result.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("questionId").GetGuid()).ToArray();
        var questions = await db.Questions.Include(q => q.Options).Where(q => ids.Contains(q.QuestionId)).ToListAsync();
        Assert.Equal(500, questions.Count);
        Assert.All(questions, question => Assert.Equal(new short[] { 1, 2, 3, 4 }, question.Options.OrderBy(o => o.DisplayOrder).Select(o => o.DisplayOrder)));
    }

    [Theory]
    [InlineData(2, 13, "A,B", "CORRECT_COUNT")]
    [InlineData(3, 13, "A", "CORRECT_COUNT")]
    [InlineData(4, 7, "Forbidden essay option", "ESSAY_OPTIONS")]
    [InlineData(2, 6, "1.234", "INVALID_SCORE")]
    [InlineData(2, 4, "0", "INVALID_TYPE")]
    [InlineData(2, 4, "Coding", "INVALID_CODING_KEY")]
    [InlineData(2, 1, "Missing topic", "INVALID_TOPIC")]
    [InlineData(4, 16, "-1", "INVALID_MAX_WORDS")]
    [InlineData(2, 13, "F", "OPTION_NOT_FOUND")]
    [InlineData(2, 14, "Not Essay", "ESSAY_FIELDS")]
    public async Task Row_Errors_Have_Excel_Locations_And_No_Partial_Import(int row, int column, string value, string errorCode)
    {
        var scenario = await SetupAsync();
        var bytes = QuestionImportWorkbookTests.FillExamples(await Download(scenario), sheet => sheet.Cell(row, column).Value = value);
        using var validation = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes));
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        var preview = await Data(validation);
        Assert.False(preview.GetProperty("canImport").GetBoolean());
        Assert.Contains(preview.GetProperty("errors").EnumerateArray(), issue =>
            issue.GetProperty("code").GetString() == errorCode && issue.GetProperty("rowNumber").GetInt32() == row);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var count = await db.Questions.CountAsync();
        using var commit = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, commit.StatusCode);
        Assert.Equal(count, await db.Questions.CountAsync());
    }

    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Examiner)]
    [InlineData(UserRole.Staff)]
    [InlineData(UserRole.Admin)]
    public async Task All_Import_Endpoints_Are_Lecturer_Only(UserRole role)
    {
        var scenario = await SetupAsync(role);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, PathFor(scenario) + "/template", scenario.Actor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form([1]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form([1]))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, PathFor(scenario) + "/template", null)).StatusCode);
    }

    [Fact]
    public async Task Other_School_And_Wrong_Subject_Template_Are_Blocked()
    {
        var scenario = await SetupAsync();
        var second = await SetupAsync();
        var bytes = QuestionImportWorkbookTests.FillExamples(await Download(scenario));
        using var response = await Send(HttpMethod.Post, PathFor(second) + "/validate", scenario.Actor, Form(bytes));
        Assert.Contains((await Data(response)).GetProperty("errors").EnumerateArray(), e => e.GetProperty("code").GetString() == "SUBJECT_MISMATCH");
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var foreign = await db.Universities.FirstAsync(u => u.UniversityId != scenario.Actor.UniversityId);
        var subject = new Subject { UniversityId = foreign.UniversityId, SubjectCode = Guid.NewGuid().ToString("N")[..12] };
        db.Add(subject);
        await db.SaveChangesAsync();
        var path = $"/api/v1/subjects/{subject.SubjectId}/questions/import";
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, path + "/template", scenario.Actor)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, path + "/validate", scenario.Actor, Form(bytes))).StatusCode);
    }

    [Fact]
    public async Task Changed_File_And_Catalog_Are_Revalidated_Before_Commit()
    {
        var scenario = await SetupAsync();
        var template = await Download(scenario);
        var bytes = QuestionImportWorkbookTests.FillExamples(template);
        var preview = await Data(await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes)));
        var changed = QuestionImportWorkbookTests.FillExamples(template, sheet => sheet.Cell(2, 3).Value = "Edited after validation");
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(changed, preview))).StatusCode);
        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var selectedId = Guid.Parse(workbook.Worksheet("Lists").Cell(2, 2).GetString());
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.SingleAsync(t => t.TopicId == selectedId);
        topic.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview))).StatusCode);
    }

    [Fact]
    public async Task Duplicate_Warnings_Require_Current_Explicit_Acknowledgement()
    {
        var scenario = await SetupAsync();
        var bytes = QuestionImportWorkbookTests.FillExamples(await Download(scenario), sheet => sheet.Cell(3, 3).Value = sheet.Cell(2, 3).Value);
        var preview = await Data(await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes)));
        Assert.True(preview.GetProperty("requiresWarningAcknowledgement").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview, true, new string('0', 64)))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview, true))).StatusCode);
        // Reusing the old acknowledgement must not hide new bank-duplicate warnings.
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview, true))).StatusCode);
    }

    [Fact]
    public async Task Hidden_Mapping_Does_Not_Grant_Access_To_Another_Subjects_Topic()
    {
        var scenario = await SetupAsync();
        var other = await SetupAsync();
        var original = QuestionImportWorkbookTests.FillExamples(await Download(scenario));
        using var source = new MemoryStream(original);
        using var workbook = new XLWorkbook(source);
        workbook.Worksheet("Lists").Cell(2, 2).Value = other.Topic.TopicId.ToString();
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        var bytes = output.ToArray();
        var preview = await Data(await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes)));
        Assert.False(preview.GetProperty("canImport").GetBoolean());
        Assert.Contains(preview.GetProperty("errors").EnumerateArray(), error => error.GetProperty("code").GetString() == "INVALID_TOPIC");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview))).StatusCode);
    }

    [Fact]
    public async Task Oversized_And_Corrupt_Uploads_Are_Handled()
    {
        var scenario = await SetupAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form([1, 2, 3]))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor,
            Form(new byte[5 * 1024 * 1024 + 1]))).StatusCode);
    }
}
