using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AudioGenerationApiTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private sealed record Scenario(AppUser Lecturer, Subject Subject, Topic Topic);

    private async Task<Scenario> SetupAsync(Guid? universityId = null)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var university = universityId ?? (await db.Universities.OrderBy(u => u.Code).FirstAsync()).UniversityId;
        var lecturer = await UserAsync(db, university, UserRole.Lecturer);
        var subject = new Subject { UniversityId = university, SubjectCode = Guid.NewGuid().ToString("N")[..12], SubjectNameEn = "Audio subject" };
        var topic = new Topic { SubjectId = subject.SubjectId, TopicName = "Audio topic" };
        db.AddRange(subject, topic);
        await db.SaveChangesAsync();
        return new Scenario(lecturer, subject, topic);
    }

    private static async Task<AppUser> UserAsync(LearnAbleDbContext db, Guid universityId, UserRole role)
    {
        var user = new AppUser
        {
            UniversityId = universityId,
            Role = role,
            Status = UserStatus.Active,
            FullName = role.ToString(),
            UserCode = Guid.NewGuid().ToString("N")[..16],
            Email = $"{Guid.NewGuid():N}@example.com"
        };
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<AppUser> UserAsync(Scenario scenario, UserRole role)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        return await UserAsync(db, scenario.Lecturer.UniversityId, role);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AppUser user, object? body = null)
    {
        var token = new JwtService(Options.Create(new JwtSettings
        { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
            .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _client.SendAsync(request);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("data");
    }

    /// <summary>Creates a question and two options through the public API, as a lecturer would.</summary>
    private async Task<(Guid QuestionId, Guid[] OptionIds)> CreateQuestionAsync(Scenario scenario, string content = "Thủ đô của Việt Nam là gì?")
    {
        var created = await DataAsync(await SendAsync(HttpMethod.Post, "/questions", scenario.Lecturer, new
        {
            topicId = scenario.Topic.TopicId,
            examTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId,
            content,
            questionType = "Single",
            difficulty = "Easy",
            defaultScore = 1
        }), HttpStatusCode.Created);
        var questionId = created.GetProperty("questionId").GetGuid();
        var options = new List<Guid>();
        foreach (var (text, order) in new[] { ("Hà Nội", 1), ("Huế", 2) })
        {
            var option = await DataAsync(await SendAsync(HttpMethod.Post, "/questionoptions", scenario.Lecturer,
                new { questionId, content = text, isCorrect = order == 1, displayOrder = order }), HttpStatusCode.Created);
            options.Add(option.GetProperty("optionId").GetGuid());
        }

        return (questionId, options.ToArray());
    }

    [Fact]
    public async Task ImportedQuestionsAreQueuedAndSummaryReportsProgress()
    {
        var scenario = await SetupAsync();
        var path = $"/subjects/{scenario.Subject.SubjectId}/questions/import";
        using var templateResponse = await SendAsync(HttpMethod.Get, path + "/template", scenario.Lecturer);
        var bytes = QuestionImportWorkbookTests.FillExamples(await templateResponse.Content.ReadAsByteArrayAsync());
        MultipartFormDataContent Form(JsonElement? preview = null)
        {
            var content = new MultipartFormDataContent();
            content.Add(new ByteArrayContent(bytes), "file", "questions.xlsx");
            if (preview is { } value)
            {
                content.Add(new StringContent(value.GetProperty("fileSha256").GetString()!), "expectedFileSha256");
            }

            return content;
        }

        async Task<HttpResponseMessage> PostFormAsync(string url, MultipartFormDataContent content)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1" + url) { Content = content };
            var token = new JwtService(Options.Create(new JwtSettings
            { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
                .GenerateAccessToken(scenario.Lecturer.UserId, scenario.Lecturer.FullName, scenario.Lecturer.Email, "Lecturer", scenario.Lecturer.UniversityId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await _client.SendAsync(request);
        }

        var preview = await DataAsync(await PostFormAsync(path + "/validate", Form()));
        var imported = await DataAsync(await PostFormAsync(path, Form(preview)), HttpStatusCode.Created);
        var segmentCount = imported.GetProperty("importedQuestions").GetInt32() + imported.GetProperty("importedOptions").GetInt32();

        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var generations = await db.QuestionAudioGenerations.Where(g => g.Question.Topic.SubjectId == scenario.Subject.SubjectId).ToListAsync();
            Assert.Equal(segmentCount, generations.Count);
            Assert.All(generations, g => Assert.Equal(AudioGenerationStatus.Pending, g.Status));
            var failed = generations.First(g => g.OptionId != null);
            failed.Status = AudioGenerationStatus.Failed;
            failed.LastError = "TTS rejected the request (HTTP 422).";
            await db.SaveChangesAsync();
        }

        var summary = await DataAsync(await SendAsync(HttpMethod.Get, $"/question-audio-generation/summary?subjectId={scenario.Subject.SubjectId}", scenario.Lecturer));
        Assert.Equal(segmentCount, summary.GetProperty("totalSegments").GetInt32());
        Assert.Equal(segmentCount - 1, summary.GetProperty("pending").GetInt32());
        Assert.Equal(1, summary.GetProperty("failed").GetInt32());
        Assert.Equal(0, summary.GetProperty("ready").GetInt32());
        Assert.False(summary.GetProperty("workerEnabled").GetBoolean());
        var failedSegment = Assert.Single(summary.GetProperty("failedSegments").EnumerateArray());
        Assert.Equal("Failed", failedSegment.GetProperty("generationStatus").GetString());
        Assert.Equal("TTS rejected the request (HTTP 422).", failedSegment.GetProperty("lastError").GetString());
    }

    [Fact]
    public async Task QuestionDetailListsTheQuestionAndEachOption()
    {
        var scenario = await SetupAsync();
        var (questionId, optionIds) = await CreateQuestionAsync(scenario);

        var detail = await DataAsync(await SendAsync(HttpMethod.Get, $"/question-audio-generation/questions/{questionId}", scenario.Lecturer));

        Assert.Equal(3, detail.GetProperty("totalSegments").GetInt32());
        Assert.Equal(0, detail.GetProperty("ready").GetInt32());
        var segments = detail.GetProperty("segments").EnumerateArray().ToList();
        Assert.Equal(JsonValueKind.Null, segments[0].GetProperty("optionId").ValueKind);
        Assert.Equal(optionIds, segments.Skip(1).Select(s => s.GetProperty("optionId").GetGuid()));
        Assert.All(segments, s => Assert.Equal("Pending", s.GetProperty("generationStatus").GetString()));
    }

    [Fact]
    public async Task RetryRequeuesFailedAndNeverQueuedSegments()
    {
        var scenario = await SetupAsync();
        var (questionId, optionIds) = await CreateQuestionAsync(scenario);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var generation = await db.QuestionAudioGenerations.SingleAsync(g => g.OptionId == optionIds[0]);
            generation.Status = AudioGenerationStatus.Failed;
            generation.AttemptCount = 5;
            // A legacy segment that predates TTS: no generation row and no audio.
            db.QuestionAudioGenerations.Remove(await db.QuestionAudioGenerations.SingleAsync(g => g.OptionId == optionIds[1]));
            await db.SaveChangesAsync();
        }

        var result = await DataAsync(await SendAsync(HttpMethod.Post, "/question-audio-generation/retry", scenario.Lecturer,
            new { subjectId = scenario.Subject.SubjectId }), HttpStatusCode.Accepted);

        Assert.Equal(1, result.GetProperty("requeued").GetInt32());
        Assert.Equal(1, result.GetProperty("queued").GetInt32());
        await using var check = new LearnAbleDbContext(factory.DatabaseOptions);
        var rows = await check.QuestionAudioGenerations.Where(g => g.QuestionId == questionId).ToListAsync();
        Assert.Equal(3, rows.Count);
        Assert.All(rows, g => Assert.Equal(AudioGenerationStatus.Pending, g.Status));
        Assert.Equal(0, rows.Single(g => g.OptionId == optionIds[0]).AttemptCount);
    }

    [Fact]
    public async Task AccessFollowsQuestionRolesAndUniversity()
    {
        var scenario = await SetupAsync();
        var (questionId, _) = await CreateQuestionAsync(scenario);
        var student = await UserAsync(scenario, UserRole.Student);
        var examiner = await UserAsync(scenario, UserRole.Examiner);
        var summary = $"/question-audio-generation/summary?subjectId={scenario.Subject.SubjectId}";

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, summary, student)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, summary, examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Post, "/question-audio-generation/retry", examiner, new { questionId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/question-audio-generation/retry", scenario.Lecturer, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, "/question-audio-generation/summary", scenario.Lecturer)).StatusCode);

        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var otherUniversity = (await db.Universities.OrderBy(u => u.Code).Skip(1).FirstAsync()).UniversityId;
        var foreignLecturer = await UserAsync(db, otherUniversity, UserRole.Lecturer);
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/question-audio-generation/questions/{questionId}", foreignLecturer)).StatusCode);
        var foreignSummary = await DataAsync(await SendAsync(HttpMethod.Get, summary, foreignLecturer));
        Assert.Equal(0, foreignSummary.GetProperty("totalSegments").GetInt32());
    }

    [Fact]
    public async Task WorkerResolvedFromTheHostPublishesAudioAcrossUniversityScope()
    {
        var scenario = await SetupAsync();
        var (questionId, optionIds) = await CreateQuestionAsync(scenario);
        var tts = new FakeTtsClient();
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ITtsClient>();
            services.AddSingleton<ITtsClient>(tts);
        }));

        // The worker runs outside any HTTP request, so it has no university claim.
        for (var pass = 0; pass < 50; pass++)
        {
            await using var scope = host.Services.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<AudioGenerationProcessor>().RunOnceAsync(CancellationToken.None) == AudioGenerationPassResult.Idle)
            {
                break;
            }
        }

        var detail = await DataAsync(await SendAsync(HttpMethod.Get, $"/question-audio-generation/questions/{questionId}", scenario.Lecturer));
        Assert.Equal(3, detail.GetProperty("ready").GetInt32());
        Assert.All(detail.GetProperty("segments").EnumerateArray(), s => Assert.True(s.GetProperty("hasAudio").GetBoolean()));
        var playback = await DataAsync(await SendAsync(HttpMethod.Get, $"/questionoptions/{optionIds[0]}/audio", scenario.Lecturer));
        Assert.Equal("audio/mpeg", playback.GetProperty("audio").GetProperty("contentType").GetString());
        Assert.Contains("/tts/", playback.GetProperty("url").GetString());
    }
}
