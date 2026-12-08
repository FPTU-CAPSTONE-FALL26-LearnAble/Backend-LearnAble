using System.Net;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAuthoringTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OfficialDraftCanBeDeletedBeforeSeal(bool withQuestion)
    {
        var x = await Setup();
        var tag = x.Tag;
        if (withQuestion)
        {
            var question = await Bank(x.Topic);
            var selected = await Select(x, new ExamQuestionSelectionModel(question.QuestionId, 1));
            Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
            tag = selected.Headers.ETag!.ToString();
        }
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var exam = await db.ExamSubjects.SingleAsync(e => e.ExamSubjectId == x.Subject);
            exam.Purpose = "Official";
            exam.RequiresSealing = true;
            if (withQuestion)
                db.Add(new ExamPaperScenarioAudio { ExamPaperId = x.Paper, Bucket = "test-bucket",
                    ObjectKey = $"scenario/{x.Paper:D}.wav" });
            await db.SaveChangesAsync();
        }
        var response = await Send(HttpMethod.Delete, $"/exampapers/{x.Paper}", x.User, tag: tag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.False(await verify.ExamPapers.AnyAsync(p => p.ExamPaperId == x.Paper));
        Assert.Equal(withQuestion, await verify.ExamAssetCleanups.AnyAsync(a => a.ObjectKey.Contains(x.Paper.ToString())));
        if (withQuestion)
            Assert.True(await verify.ExamAssetCleanups.AnyAsync(a => a.ObjectKey == $"scenario/{x.Paper:D}.wav"));
    }

    [Fact]
    public async Task ReferencedDraftIsRejectedWithoutDeletingAssets()
    {
        var x = await Setup();
        var question = await Bank(x.Topic);
        var selected = await Select(x, new ExamQuestionSelectionModel(question.QuestionId, 1));
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            db.Add(new PracticeSession { ExamPaperId = x.Paper, ExamPaper = (await db.ExamPapers.FindAsync(x.Paper))!,
                Name = "Referenced", Status = "Draft" });
            await db.SaveChangesAsync();
        }
        var beforeDeletes = factory.Storage.Deletes;
        var response = await Send(HttpMethod.Delete, $"/exampapers/{x.Paper}", x.User, tag: selected.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.True(await verify.ExamPapers.AnyAsync(p => p.ExamPaperId == x.Paper));
        Assert.Equal(beforeDeletes, factory.Storage.Deletes);
    }

    [Fact]
    public async Task DraftDeletionRequiresOwnerAndCurrentRevision()
    {
        var x = await Setup();
        var other = await User(foreign: true);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/exampapers/{x.Paper}", other, tag: x.Tag)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Delete, $"/exampapers/{x.Paper}", x.User)).StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.True(await db.ExamPapers.AnyAsync(p => p.ExamPaperId == x.Paper));
    }
}
