using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Services.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAttemptTests
{
    [Fact]
    public async Task AttemptKeepsScenarioAndDependentQuestionOrderAfterPaperChanges()
    {
        var scenario = await SetupAsync();
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var paper = await db.ExamPapers.SingleAsync(x => x.ExamPaperId == scenario.Paper.PaperId);
            paper.PreserveQuestionOrder = true;
            paper.Scenario = "Original scenario";
            paper.ScenarioSnapshot = JsonSerializer.Serialize(new ExamScenarioSnapshot(paper.Scenario, "Answer in order", true, null),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            await db.SaveChangesAsync();
        }
        var started = await DataAsync(await StartAsync(scenario), HttpStatusCode.Created);
        Assert.Equal("Original scenario", started.GetProperty("scenario").GetProperty("content").GetString());
        var expected = new[] { scenario.Paper.SingleId, scenario.Paper.MultipleId, scenario.Paper.EssayId };
        Assert.Equal(expected, started.GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("attemptQuestionId").GetGuid()));
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var paper = await db.ExamPapers.SingleAsync(x => x.ExamPaperId == scenario.Paper.PaperId);
            paper.ScenarioSnapshot = null;
            paper.Scenario = "Later scenario";
            await db.SaveChangesAsync();
        }
        var resumed = await DataAsync(await StartAsync(scenario));
        Assert.Equal("Original scenario", resumed.GetProperty("scenario").GetProperty("content").GetString());
        Assert.Equal(expected, resumed.GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("attemptQuestionId").GetGuid()));
    }
}
