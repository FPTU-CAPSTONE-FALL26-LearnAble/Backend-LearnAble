using System.Net;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImportApiTests
{
    [Fact]
    public async Task PracticeImportRequiresSharingAcknowledgementAndPersistsDraftPurpose()
    {
        var scenario = await SetupAsync();
        using var input = new MemoryStream(QuestionImportWorkbookTests.FillExamples(await Download(scenario)));
        using var workbook = new XLWorkbook(input);
        workbook.Worksheet("Exam").Cell(4, 2).Value = "Practice";
        using var stream = new MemoryStream(); workbook.SaveAs(stream);
        var bytes = stream.ToArray();
        var validation = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes));
        var preview = await Data(validation);
        Assert.True(preview.GetProperty("canImport").GetBoolean());
        Assert.Equal("Practice", preview.GetProperty("purpose").GetString());
        Assert.True(preview.GetProperty("requiresWarningAcknowledgement").GetBoolean());
        var rejected = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview));
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var imported = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, Form(bytes, preview, true));
        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var saved = await db.Questions.Where(x => x.CreatedBy == scenario.Actor.UserId).ToListAsync();
        Assert.Equal(3, saved.Count);
        Assert.All(saved, x => { Assert.Equal(QuestionPurpose.Practice, x.Purpose); Assert.Equal(QuestionStatus.Draft, x.Status); });
    }
}
