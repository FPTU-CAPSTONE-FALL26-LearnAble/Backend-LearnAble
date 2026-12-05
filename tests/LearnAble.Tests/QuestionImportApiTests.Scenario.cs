using System.Net;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImportApiTests
{
    [Fact]
    public async Task ScenarioImportRequiresPaperAndRevisionAndCommitsContextWithBankQuestions()
    {
        var scenario = await SetupAsync();
        Guid paperId;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var exam = new ExamSubject
            {
                SubjectId = scenario.Subject.SubjectId,
                CreatedBy = scenario.Actor.UserId,
                SemesterId = (await db.Semesters.FirstAsync()).SemesterId,
                ExamTypeId = (await db.ExamTypes.FirstAsync()).ExamTypeId
            };
            var paper = new ExamPaper { ExamSubject = exam, PaperCode = "SCENARIO", Name = "Scenario import" };
            db.Add(paper);
            await db.SaveChangesAsync();
            paperId = paper.ExamPaperId;
        }
        var examples = QuestionImportWorkbookTests.FillExamples(await Download(scenario));
        byte[] bytes;
        using (var input = new MemoryStream(examples))
        using (var workbook = new XLWorkbook(input))
        {
            workbook.Worksheet("Exam").Cell(2, 2).Value = "Shared scenario for the paper";
            workbook.Worksheet("Exam").Cell(3, 2).Value = "Answer the questions in order";
            using var output = new MemoryStream();
            workbook.SaveAs(output);
            bytes = output.ToArray();
        }
        using var noPaper = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, Form(bytes));
        Assert.False((await Data(noPaper)).GetProperty("canImport").GetBoolean());

        using var validationForm = Form(bytes);
        validationForm.Add(new StringContent(paperId.ToString()), "examPaperId");
        using var validation = await Send(HttpMethod.Post, PathFor(scenario) + "/validate", scenario.Actor, validationForm);
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        var preview = await Data(validation);
        Assert.True(preview.GetProperty("canImport").GetBoolean());
        Assert.Equal("Shared scenario for the paper", preview.GetProperty("scenario").GetString());
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.Null((await db.ExamPapers.SingleAsync(x => x.ExamPaperId == paperId)).Scenario);
        }

        using var missingRevision = Form(bytes, preview, true);
        missingRevision.Add(new StringContent(paperId.ToString()), "examPaperId");
        using var rejected = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, missingRevision);
        Assert.Equal((HttpStatusCode)428, rejected.StatusCode);

        using var importForm = Form(bytes, preview, true);
        importForm.Add(new StringContent(paperId.ToString()), "examPaperId");
        importForm.Add(new StringContent(preview.GetProperty("paperRevision").GetRawText()), "expectedPaperRevision");
        using var imported = await Send(HttpMethod.Post, PathFor(scenario), scenario.Actor, importForm);
        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        await using var after = new LearnAbleDbContext(factory.DatabaseOptions);
        var saved = await after.ExamPapers.Include(x => x.Questions).SingleAsync(x => x.ExamPaperId == paperId);
        Assert.Equal("Shared scenario for the paper", saved.Scenario);
        Assert.Equal("Answer the questions in order", saved.Instructions);
        Assert.True(saved.PreserveQuestionOrder);
        Assert.Empty(saved.Questions);
        Assert.Equal("Pending", (await after.Set<ExamPaperScenarioAudioGeneration>().SingleAsync(x => x.ExamPaperId == paperId)).Status);
    }
}
