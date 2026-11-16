using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImportApiTests
{
    [Fact]
    public async Task PlantUml_Excel_Import_Preserves_Reference_Source_And_Format()
    {
        var scenario = await SetupAsync();
        var template = await Download(scenario);
        const string source = "@startuml\nactor Student\nStudent -> System : register\n@enduml";
        var bytes = QuestionImportWorkbookTests.FillExamples(template, sheet =>
        {
            sheet.Cell(4, 17).Value = "PlantUml";
            sheet.Cell(4, 16).Clear();
            sheet.Cell(4, 14).Value = source;
        });
        using var validation = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes));
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        var preview = await Data(validation);
        Assert.True(preview.GetProperty("canImport").GetBoolean());
        using var result = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview));
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var body = await Data(result);
        var ids = body.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("questionId").GetGuid()).ToArray();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var essay = await db.Questions.SingleAsync(q => ids.Contains(q.QuestionId) && q.QuestionType == QuestionType.Essay);
        Assert.Equal("PlantUml", essay.AnswerFormat);
        Assert.Null(essay.MaxWords);
        Assert.Equal(source, essay.ReferenceAnswer);
    }

    [Theory]
    [InlineData("Essay", "PlantUml", null, 201, "PlantUml")]
    [InlineData("Essay", null, 200, 201, "Text")]
    [InlineData("Essay", "PlantUml", 200, 400, null)]
    [InlineData("Single", "PlantUml", null, 400, null)]
    [InlineData("Essay", "Mermaid", null, 400, null)]
    public async Task Create_Question_Validates_And_Returns_Answer_Format(string type, string? format, int? maxWords, int status, string? expected)
    {
        var scenario = await SetupAsync();
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var examType = await db.ExamTypes.FirstAsync();
        using var response = await Send(HttpMethod.Post, "/api/v1/questions", scenario.Actor, JsonContent.Create(new
        {
            topicId = scenario.Topic.TopicId, examTypeId = examType.ExamTypeId,
            questionType = type, answerFormat = format, maxWords, content = "Model requirements in PlantUML", difficulty = "Medium", defaultScore = 5
        }));
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        if (expected is not null)
        {
            var question = await Data(response);
            Assert.Equal(expected, question.GetProperty("answerFormat").GetString());
        }
    }
}
