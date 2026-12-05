using System.Net;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.API.Models.RequestModel;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAuthoringTests
{
    [Fact]
    public async Task AuthorCanSaveScenarioQueueAudioAndOtherLecturersCannotReadIt()
    {
        var scenario = await Setup();
        var updated = await Send(HttpMethod.Put, $"/exampapers/{scenario.Paper}", scenario.User,
            new ExamPaperRequestModel("A", "Scenario paper", "Shared story", "Draw diagrams", true), scenario.Tag);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var data = await Data(updated);
        Assert.Equal("Shared story", data.GetProperty("scenario").GetString());
        Assert.True(data.GetProperty("preserveQuestionOrder").GetBoolean());
        var audio = await Send(HttpMethod.Get, $"/exampapers/{scenario.Paper}/scenario-audio", scenario.User);
        Assert.Equal(HttpStatusCode.OK, audio.StatusCode);
        Assert.Equal("Pending", (await Data(audio)).GetProperty("status").GetString());
        var preview = await Send(HttpMethod.Get, $"/exampapers/{scenario.Paper}/preview", scenario.User);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var previewData = await Data(preview);
        Assert.Equal("Shared story", previewData.GetProperty("scenario").GetProperty("content").GetString());
        Assert.Equal("Draw diagrams", previewData.GetProperty("instructions").GetString());
        var other = await User();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/exampapers/{scenario.Paper}/scenario-audio", other)).StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.Single(await db.Set<ExamPaperScenarioAudioGeneration>().Where(x => x.ExamPaperId == scenario.Paper).ToListAsync());
    }
}
