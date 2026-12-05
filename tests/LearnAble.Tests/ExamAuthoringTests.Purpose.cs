using System.Net;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAuthoringTests
{
    [Fact]
    public async Task PracticePaperRejectsOfficialEvenByIdAndAcceptsSharedActivePractice()
    {
        var setup = await Setup();
        var question = await Bank(setup.Topic);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var source = await db.Questions.SingleAsync(x => x.QuestionId == question.QuestionId);
        source.Purpose = QuestionPurpose.Official;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await Select(setup, new ExamQuestionSelectionModel(question.QuestionId, 1))).StatusCode);
        Assert.False(await db.ExamQuestions.AnyAsync(x => x.ExamPaperId == setup.Paper));
        source.Purpose = QuestionPurpose.Practice;
        source.CreatedBy = (await User()).UserId;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.OK, (await Select(setup, new ExamQuestionSelectionModel(question.QuestionId, 1))).StatusCode);
    }
}
