using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamAttemptTests
{
    [Fact]
    public async Task OfficialCodingLocksAutosaveAndWaitsForFinalScoreBeforeAutoGrading()
    {
        var scenario = await SetupAsync(open: false);
        var examiner = new AppUser
        {
            UniversityId = scenario.Student.UniversityId,
            Role = UserRole.Examiner,
            Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com",
            FullName = "Coding Examiner"
        };
        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            db.Add(examiner);
            var row = await db.ExamQuestions.SingleAsync(q => q.ExamQuestionId == scenario.Paper.SingleId);
            var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
            var original = JsonSerializer.Deserialize<FrozenQuestion>(row.QuestionSnapshot, json)!;
            var frozen = original with
            {
                QuestionType = LearnAble.BE.Services.Enums.QuestionType.Coding,
                Options = [],
                CodingInputAudio = original.Audio with { ObjectKey = "frozen-coding-input.wav" },
                CodingOutputAudio = original.Audio with { ObjectKey = "frozen-coding-output.wav" },
                Coding = new("Read a line", "Print a line", "One line", "", 2, 5, 128000,
                    [new("example", "example", 1, true), new("OFFICIAL-HIDDEN", "expected", 3, false)])
            };
            row.QuestionSnapshot = JsonSerializer.Serialize(frozen, json);
            await db.SaveChangesAsync();
        }

        await DataAsync(await OpenAsync(scenario, new { examPaperId = scenario.Paper.PaperId }));
        var attempt = await DataAsync(await StartAsync(scenario), HttpStatusCode.Created);
        var attemptId = attempt.GetProperty("attemptId").GetGuid();
        Assert.DoesNotContain("OFFICIAL-HIDDEN", attempt.GetRawText(), StringComparison.Ordinal);
        var codingView = attempt.GetProperty("questions").EnumerateArray()
            .Single(q => q.GetProperty("attemptQuestionId").GetGuid() == scenario.Paper.SingleId)
            .GetProperty("coding");
        Assert.Equal("python3", codingView.GetProperty("languageCode").GetString());
        Assert.Contains("frozen-coding-input.wav", codingView.GetProperty("inputAudio").GetProperty("url").GetString());
        Assert.Contains("frozen-coding-output.wav", codingView.GetProperty("outputAudio").GetProperty("url").GetString());

        var save = new
        {
            operationId = Guid.NewGuid(),
            baseRevision = 0,
            revision = 1,
            answer = new { kind = "Coding", languageCode = "python3", sourceCode = "print(input())" }
        };
        await DataAsync(await SaveAsync(scenario, attemptId, scenario.Paper.SingleId, save));
        await DataAsync(await SubmitAsync(scenario, attemptId,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        var gradebookPath = $"/examschedules/{scenario.ScheduleId}/results";
        var gradebook = await SendAsync(HttpMethod.Get, gradebookPath, examiner);
        await DataAsync(gradebook);
        var tag = gradebook.Headers.ETag!.ToString();
        var blocked = await SendAsync(HttpMethod.Post, gradebookPath + "/auto-grade", examiner, etag: tag);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("CODING_GRADING_PENDING", await blocked.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        await using (var db = new LearnAbleDbContext(_baseFactory.DatabaseOptions))
        {
            var job = await db.Set<CodingSubmission>().SingleAsync(row => row.ExamAttemptId == attemptId);
            Assert.True(job.IsSelected);
            Assert.Equal("print(input())", job.SourceCode);
            job.Status = CodingJobStatus.Completed;
            job.Score = 0.5m;
            await db.SaveChangesAsync();
        }

        await DataAsync(await SendAsync(HttpMethod.Post, gradebookPath + "/auto-grade", examiner, etag: tag));
        await using var verify = new LearnAbleDbContext(_baseFactory.DatabaseOptions);
        var result = await verify.ExamQuestionResults.SingleAsync(row => row.AttemptId == attemptId &&
            row.ExamQuestionId == scenario.Paper.SingleId);
        Assert.Equal(0.5m, result.Score);
    }
}
