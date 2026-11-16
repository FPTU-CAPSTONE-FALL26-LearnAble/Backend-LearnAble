using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Services.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamGradingApiTests
{
    [Fact]
    public async Task Manual_Grading_Exposes_PlantUml_From_Attempt_Snapshot()
    {
        var s = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var snapshot = await db.AttemptQuestionSnapshots.SingleAsync(q => q.AttemptId == s.AttemptId && q.ExamQuestionId == s.EssayId);
            var frozen = JsonSerializer.Deserialize<FrozenQuestion>(snapshot.ContentSnapshot, Json)!;
            snapshot.ContentSnapshot = JsonSerializer.Serialize(frozen with { AnswerFormat = "PlantUml", MaxWords = null }, Json);
            await db.SaveChangesAsync();
        }
        await Grade(s);
        await Assign(s);
        var detail = await Data(await Send(HttpMethod.Get, $"/lecturer/exam-attempts/{s.AttemptId}/grading", s.Lecturer));
        Assert.Equal("PlantUml", Assert.Single(detail.GetProperty("questions").EnumerateArray()).GetProperty("answerFormat").GetString());
        await ScoreEssay(s);
        var reviewed = await Data(await Send(HttpMethod.Get, $"/exam-attempts/{s.AttemptId}/grading", s.Examiner));
        Assert.Equal("Complete", reviewed.GetProperty("gradingStatus").GetString());
        Assert.Equal("PlantUml", reviewed.GetProperty("questions").EnumerateArray().Single(q => q.GetProperty("attemptQuestionId").GetGuid() == s.EssayId).GetProperty("answerFormat").GetString());
    }
}
