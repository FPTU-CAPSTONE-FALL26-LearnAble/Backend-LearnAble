using System.Net;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Coding;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImportApiTests
{
    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public async Task CodingWorkbookValidatesAndPersistsOnlyCompleteDrafts(int hiddenWeight, bool canImport)
    {
        var scenario = await SetupAsync();
        var template = QuestionImportWorkbookTests.FillExamples(await Download(scenario));
        using var input = new MemoryStream(template);
        using var workbook = new XLWorkbook(input);
        var questions = workbook.Worksheet("Questions");
        var examples = workbook.Worksheet("Examples");
        for (var column = 1; column <= 18; column++)
        {
            questions.Cell(5, column).Value = examples.Cell(5, column).Value;
        }
        const string starter = "a, b = map(int, input().split())\n# Keep this line\n";
        const string hidden = "  -2 4\n";
        workbook.Worksheet("CodingSettings").Cell(2, 1).InsertData(new object[][]
        {
            ["CODE_001", "Two integers", "Print the sum", "", 1, 3, 64000]
        });
        workbook.Worksheet("CodingStarterCodes").Cell(2, 1).InsertData(new[]
        {
            new[] { "CODE_001", "python3", starter }
        });
        workbook.Worksheet("CodingTestCases").Cell(2, 1).InsertData(new object[][]
        {
            ["CODE_001", "1 2", "3", 1, true],
            ["CODE_001", hidden, "2\n", hiddenWeight, false]
        });
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        var bytes = output.ToArray();

        using var validation = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes));
        var preview = await Data(validation);
        Assert.Equal(canImport, preview.GetProperty("canImport").GetBoolean());
        Assert.DoesNotContain("Keep this line", preview.GetRawText(), StringComparison.Ordinal);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var before = await db.Questions.CountAsync();
        using var result = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview));
        if (!canImport)
        {
            Assert.Contains(preview.GetProperty("errors").EnumerateArray(), issue =>
                issue.TryGetProperty("sheet", out var sheet) && sheet.GetString() == "CodingTestCases" &&
                issue.GetProperty("rowNumber").GetInt32() == 3 &&
                issue.GetProperty("code").GetString() == "INVALID_TEST_WEIGHT");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, result.StatusCode);
            Assert.Equal(before, await db.Questions.CountAsync());
            return;
        }

        var details = preview.GetProperty("rows")[3].GetProperty("coding");
        Assert.Equal(1, details.GetProperty("publicTestCount").GetInt32());
        Assert.Equal(1, details.GetProperty("hiddenTestCount").GetInt32());
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var body = await Data(result);
        Assert.Equal(4, body.GetProperty("importedQuestions").GetInt32());
        var id = body.GetProperty("items")[3].GetProperty("questionId").GetGuid();
        var question = await db.Questions.Include(q => q.Options).SingleAsync(q => q.QuestionId == id);
        Assert.Equal(QuestionType.Coding, question.QuestionType);
        Assert.Equal(QuestionStatus.Draft, question.Status);
        Assert.Empty(question.Options);
        var definition = CodingQuestionRules.Read(question.CodingConfigurationJson);
        Assert.NotNull(definition);
        Assert.Equal(starter, definition.StarterCodes!["python3"]);
        Assert.Equal(hidden, definition.TestCases[1].Input);
        Assert.Equal("2\n", definition.TestCases[1].ExpectedOutput);
    }
}
