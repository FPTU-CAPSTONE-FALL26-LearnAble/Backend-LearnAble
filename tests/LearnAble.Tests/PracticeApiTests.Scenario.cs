using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Services.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class PracticeApiTests
{
    [Fact]
    public async Task PracticeFreezesScenarioAtSessionCreationAndKeepsQuestionOrder()
    {
        var scenario = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var paper = await db.ExamPapers.Include(x => x.ExamSubject).SingleAsync(x => x.ExamPaperId == scenario.Paper.PaperId);
            paper.PreserveQuestionOrder = true;
            paper.ExamSubject.ShuffleQuestions = true;
            paper.ScenarioSnapshot = JsonSerializer.Serialize(new ExamScenarioSnapshot("Session scenario", "Instructions", true, null),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            await db.SaveChangesAsync();
        }
        var session = await Transition(scenario, await Populate(scenario, await Create(scenario)), "open");
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var paper = await db.ExamPapers.SingleAsync(x => x.ExamPaperId == scenario.Paper.PaperId);
            paper.ScenarioSnapshot = null;
            await db.SaveChangesAsync();
        }
        var id = session.GetProperty("sessionId").GetGuid();
        var attempt = await Data(await Send(Student(id) + "/attempt", scenario.Student, HttpMethod.Post));
        Assert.Equal("Session scenario", attempt.GetProperty("scenario").GetProperty("content").GetString());
        Assert.Equal(new[] { scenario.Paper.SingleId, scenario.Paper.MultipleId, scenario.Paper.EssayId },
            attempt.GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("attemptQuestionId").GetGuid()));
    }
}
