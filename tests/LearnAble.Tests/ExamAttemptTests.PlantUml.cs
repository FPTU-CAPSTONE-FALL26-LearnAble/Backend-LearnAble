using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories;
using LearnAble.BE.Services.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAttemptTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Essay_Format_Comes_From_Frozen_Paper_And_Code_Roundtrips(bool plantUml)
    {
        var scenario = await SetupAsync();
        if (plantUml)
        {
            await using var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
            var question = await db.ExamQuestions.SingleAsync(x => x.ExamQuestionId == scenario.Paper.EssayId);
            var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
            var frozen = JsonSerializer.Deserialize<FrozenQuestion>(question.QuestionSnapshot, json)!;
            question.QuestionSnapshot = JsonSerializer.Serialize(frozen with { AnswerFormat = "PlantUml", MaxWords = null }, json);
            // Changing the bank question must not change the published paper's answer format.
            (await db.Questions.SingleAsync(x => x.QuestionId == question.QuestionId)).AnswerFormat = "Text";
            await db.SaveChangesAsync();
        }
        var attemptId = await StartedAttemptAsync(scenario);
        const string code = "  @startuml\r\nactor Student\r\nStudent -> Library : borrow\r\n  ";
        // An incomplete diagram is a valid draft: the BE does not execute PlantUML.
        await DataAsync(await SaveAsync(scenario, attemptId, scenario.Paper.EssayId,
            new { operationId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = code } }));
        var session = await DataAsync(await SendAsync(HttpMethod.Get, $"/exam-attempts/{attemptId}", scenario.Student));
        var essay = session.GetProperty("questions").EnumerateArray().Single(q => q.GetProperty("attemptQuestionId").GetGuid() == scenario.Paper.EssayId);
        Assert.Equal(plantUml ? "PlantUml" : "Text", essay.GetProperty("answerFormat").GetString());
        Assert.DoesNotContain(ExamAttemptTestData.ReferenceAnswerSecret, session.GetRawText());
        Assert.DoesNotContain(ExamAttemptTestData.GradingCriteriaSecret, session.GetRawText());
        var answer = session.GetProperty("answers").EnumerateArray().Single(q => q.GetProperty("attemptQuestionId").GetGuid() == scenario.Paper.EssayId);
        Assert.Equal(code, answer.GetProperty("answer").GetProperty("text").GetString());
        await DataAsync(await SubmitAsync(scenario, attemptId, new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(scenario, attemptId, scenario.Paper.EssayId,
            new { operationId = Guid.NewGuid(), baseRevision = 1, revision = 2, answer = new { kind = "Essay", text = "changed" } })).StatusCode);
    }
}
