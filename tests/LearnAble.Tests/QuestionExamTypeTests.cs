using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class QuestionExamTypeTests : IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly HttpClient _client;
    private sealed record Scenario(AppUser Lecturer, AppUser Examiner, Guid FirstType, Guid OtherType, Guid FirstQuestion,
        Guid OtherQuestion, Guid PaperId, Guid ExamId);

    public QuestionExamTypeTests(AudioApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser user, object? body = null, string? tag = null)
    {
        var token = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests",
            Audience = "AudioTests",
            AccessTokenExpiryMinutes = 60
        }))
            .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private async Task<Scenario> SetupAsync()
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(x => x.Role == UserRole.Lecturer && x.Status == UserStatus.Active);
        var examiner = new AppUser
        {
            UniversityId = lecturer.UniversityId,
            Role = UserRole.Examiner,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        var topic = await db.Topics.FirstAsync(x => x.Subject.UniversityId == lecturer.UniversityId);
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == lecturer.UniversityId);
        var firstType = new ExamType { Code = Guid.NewGuid().ToString("N"), Name = "First type" };
        var otherType = new ExamType { Code = Guid.NewGuid().ToString("N"), Name = "Other type" };
        db.AddRange(examiner, firstType, otherType);
        await db.SaveChangesAsync();
        async Task<Guid> QuestionAsync(Guid type)
        {
            var response = await SendAsync(HttpMethod.Post, "/questions", lecturer, new
            {
                topicId = topic.TopicId,
                examTypeId = type,
                content = $"Essay {Guid.NewGuid():N}",
                questionType = "Essay",
                difficulty = "Easy",
                referenceAnswer = "Answer",
                maxWords = 100
            });
            var json = await DataAsync(response);
            Assert.Equal(type, json.GetProperty("examTypeId").GetGuid());
            var id = json.GetProperty("questionId").GetGuid();
            var question = (await db.Questions.FindAsync(id))!;
            question.Status = QuestionStatus.Active;
            var key = $"audio/{id:N}.mp3";
            db.Add(new QuestionAudio
            {
                QuestionId = id,
                Bucket = "learnanble",
                ObjectKey = key,
                OriginalFileName = "q.mp3",
                ContentType = "audio/mpeg",
                SizeBytes = 417
            });
            _factory.Storage.Objects[key] = AudioApiTests.Mp3();
            // The fixture stands in for finished TTS generation, which also gates approval.
            foreach (var generation in db.QuestionAudioGenerations.Where(g => g.QuestionId == id))
                generation.Status = AudioGenerationStatus.Ready;
            await db.SaveChangesAsync();
            return id;
        }
        var first = await QuestionAsync(firstType.ExamTypeId);
        var other = await QuestionAsync(otherType.ExamTypeId);
        var examId = (await DataAsync(await SendAsync(HttpMethod.Post, "/examsubjects", lecturer,
            new { subjectId = topic.SubjectId, examTypeId = firstType.ExamTypeId, semesterId = semester.SemesterId, name = "Type exam" })))
            .GetProperty("examSubjectId").GetGuid();
        // Legacy schema compatibility is tested separately from the new sealing pipeline.
        (await db.ExamSubjects.FindAsync(examId))!.RequiresSealing = false; await db.SaveChangesAsync();
        var paperId = (await DataAsync(await SendAsync(HttpMethod.Post, $"/examsubjects/{examId}/papers", lecturer,
            new { paperCode = "A", name = "A" }))).GetProperty("examPaperId").GetGuid();
        return new Scenario(lecturer, examiner, firstType.ExamTypeId, otherType.ExamTypeId, first, other, paperId, examId);
    }

    private async Task<HttpResponseMessage> SelectAsync(Scenario scenario, Guid questionId)
    {
        var get = await SendAsync(HttpMethod.Get, $"/exampapers/{scenario.PaperId}", scenario.Lecturer);
        await DataAsync(get);
        return await SendAsync(HttpMethod.Put, $"/exampapers/{scenario.PaperId}/questions", scenario.Lecturer,
            new { questions = new[] { new { questionId, maxScore = 1 } } }, get.Headers.ETag!.ToString());
    }

    [Fact]
    public async Task QuestionFilterAndExamTypeResponseExposeTheNewContract()
    {
        var scenario = await SetupAsync();
        var list = await DataAsync(await SendAsync(HttpMethod.Get, $"/questions?examTypeId={scenario.OtherType}", scenario.Lecturer));
        Assert.Equal(scenario.OtherQuestion, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("questionId").GetGuid());
        var type = await DataAsync(await SendAsync(HttpMethod.Get, $"/examtypes/{scenario.FirstType}", scenario.Lecturer));
        Assert.Equal(scenario.FirstType, type.GetProperty("examTypeId").GetGuid());
        Assert.False(type.TryGetProperty("id", out _));
        Assert.Equal("First type", (await DataAsync(await SendAsync(HttpMethod.Get, $"/questions/{scenario.FirstQuestion}", scenario.Lecturer)))
            .GetProperty("examTypeName").GetString());
    }

    [Fact]
    public async Task WrongExamTypeCannotBeSelectedEvenWhenQuestionIdIsSentManually()
    {
        var scenario = await SetupAsync();
        var available = await DataAsync(await SendAsync(HttpMethod.Get, $"/exampapers/{scenario.PaperId}/available-questions?eligibleOnly=false", scenario.Lecturer));
        Assert.DoesNotContain(available.GetProperty("items").EnumerateArray(), x => x.GetProperty("questionId").GetGuid() == scenario.OtherQuestion);
        Assert.Equal(HttpStatusCode.Conflict, (await SelectAsync(scenario, scenario.OtherQuestion)).StatusCode);
        var selected = await DataAsync(await SelectAsync(scenario, scenario.FirstQuestion));
        Assert.Equal(scenario.FirstType, selected.GetProperty("questions")[0].GetProperty("snapshot").GetProperty("examTypeId").GetGuid());
    }

    [Fact]
    public async Task QuestionCannotChangeTypeWhileSelectedAndUnreferencedChangesResetApproval()
    {
        var scenario = await SetupAsync();
        await DataAsync(await SelectAsync(scenario, scenario.FirstQuestion));
        var body = new { examTypeId = scenario.OtherType, content = "Changed", questionType = "Essay", difficulty = "Easy", maxWords = 100 };
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, $"/questions/{scenario.FirstQuestion}", scenario.Lecturer, body)).StatusCode);
        var changed = await SendAsync(HttpMethod.Put, $"/questions/{scenario.OtherQuestion}", scenario.Lecturer,
            new { examTypeId = scenario.FirstType, content = "Changed", questionType = "Essay", difficulty = "Easy", maxWords = 100 });
        await DataAsync(changed);
        var result = await DataAsync(await SendAsync(HttpMethod.Get, $"/questions/{scenario.OtherQuestion}", scenario.Lecturer));
        Assert.Equal(scenario.FirstType, result.GetProperty("examTypeId").GetGuid());
        Assert.Equal("Draft", result.GetProperty("status").GetString());
    }

    [Fact]
    public async Task MissingInactiveTypeAndDeletingReferencedCatalogAreRejected()
    {
        var scenario = await SetupAsync();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var topicId = (await db.Questions.FindAsync(scenario.FirstQuestion))!.TopicId;
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/questions", scenario.Lecturer,
            new { topicId, content = "Missing classification" })).StatusCode);
        (await db.ExamTypes.FindAsync(scenario.OtherType))!.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/questions", scenario.Lecturer,
            new { topicId, examTypeId = scenario.OtherType, content = "Inactive type" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Patch, $"/questions/{scenario.OtherQuestion}/activate", scenario.Lecturer)).StatusCode);
        var admin = new AppUser
        {
            UniversityId = scenario.Examiner.UniversityId,
            Role = UserRole.Admin,
            UserCode = Guid.NewGuid().ToString("N")[..12],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        db.Add(admin);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, $"/examtypes/{scenario.OtherType}", admin)).StatusCode);
    }

    [Fact]
    public async Task PublishedSnapshotRemainsUnchangedAndLegacyDraftRequiresReselection()
    {
        var scenario = await SetupAsync();
        var selectedResponse = await SelectAsync(scenario, scenario.FirstQuestion);
        await DataAsync(selectedResponse);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var row = await db.ExamQuestions.SingleAsync(x => x.ExamPaperId == scenario.PaperId);
        var original = row.QuestionSnapshot;
        var json = System.Text.Json.Nodes.JsonNode.Parse(original)!;
        json.AsObject().Remove("examTypeId");
        row.QuestionSnapshot = json.ToJsonString();
        await db.SaveChangesAsync();
        var get = await SendAsync(HttpMethod.Get, $"/exampapers/{scenario.PaperId}", scenario.Lecturer);
        await DataAsync(get);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Patch, $"/exampapers/{scenario.PaperId}/publish", scenario.Lecturer, tag: get.Headers.ETag!.ToString())).StatusCode);
        var reselected = await SelectAsync(scenario, scenario.FirstQuestion);
        await DataAsync(reselected);
        var published = await SendAsync(HttpMethod.Patch, $"/exampapers/{scenario.PaperId}/publish", scenario.Lecturer, tag: reselected.Headers.ETag!.ToString());
        await DataAsync(published);
        await db.Entry(row).ReloadAsync();
        var frozen = row.QuestionSnapshot;
        (await db.Questions.FindAsync(scenario.FirstQuestion))!.Content = "Bank content edited later";
        await db.SaveChangesAsync();
        await db.Entry(row).ReloadAsync();
        Assert.Equal(frozen, row.QuestionSnapshot);
    }
}
