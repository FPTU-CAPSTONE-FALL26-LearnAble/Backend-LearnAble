using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.DTOs;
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
public sealed partial class ExamAuthoringTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private Guid _bankExamTypeId;
    private Guid _bankOwner;
    private readonly HttpClient _client = factory.CreateClient();
    private async Task<AppUser> User(UserRole role = UserRole.Lecturer, bool foreign = false)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var home = (await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer)).UniversityId;
        var uni = foreign ? (await db.Universities.FirstAsync(u => u.UniversityId != home)).UniversityId : home;
        var user = new AppUser
        {
            Role = role,
            UniversityId = uni,
            Status = UserStatus.Active,
            Email = $"{Guid.NewGuid():N}@example.com",
            UserCode = Guid.NewGuid().ToString("N")[..15]
        };
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private Task<HttpResponseMessage> Send(
        HttpMethod method,
        string path,
        AppUser user,
        object? body = null,
        string? tag = null
    )
    {
        var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (tag != null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", tag);
        }

        return _client.SendAsync(request);
    }

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("data");
    }

    private async Task<(AppUser User, Guid Subject, Guid Paper, string Tag, Guid Topic)> Setup(decimal pass = 0)
    {
        var user = await User();
        _bankOwner = user.UserId;
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var subject = await db.Subjects.FirstAsync(s => s.SubjectId == topic.SubjectId);
        var semester = await db.Semesters.FirstAsync(s => s.UniversityId == subject.UniversityId);
        var type = new ExamType { UniversityId = subject.UniversityId,
            Code = Guid.NewGuid().ToString("N"),
            Name = "Final"
        };
        db.Add(type);
        await db.SaveChangesAsync();
        _bankExamTypeId = type.ExamTypeId;
        var created = await Send(HttpMethod.Post, "/examsubjects", user, new ExamSubjectRequestModel(subject.SubjectId, type.ExamTypeId, semester.SemesterId, "Final", DurationMinutes: 60, PassScore: pass, ShuffleQuestions: true, ShuffleOptions: true, Purpose: "Practice"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var parent = (await Data(created)).GetProperty("examSubjectId").GetGuid();
        // Exercise Lecturer Practice publishing with a frozen bank snapshot.
        (await db.ExamSubjects.FindAsync(parent))!.RequiresSealing = false;
        await db.SaveChangesAsync();
        var paper = await Send(HttpMethod.Post, $"/examsubjects/{parent}/papers", user, new ExamPaperRequestModel("A", "Paper A"));
        Assert.Equal(HttpStatusCode.Created, paper.StatusCode);
        Assert.NotNull(paper.Headers.Location);
        return (user, parent, (await Data(paper)).GetProperty("examPaperId").GetGuid(), paper.Headers.ETag!.ToString(), topic.TopicId);
    }

    private async Task<Question> Bank(
        Guid topic,
        QuestionType type = QuestionType.Single,
        int count = 2,
        int correct = 1,
        bool audio = true
    )
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        var q = new Question
        {
            TopicId = topic,
            CreatedBy = _bankOwner,
            Content = "Original content",
            QuestionType = type,
            Status = QuestionStatus.Active,
            Purpose = LearnAble.BE.Repositories.Enums.QuestionPurpose.Practice,
            ReferenceAnswer = type == QuestionType.Essay ? "Model answer" : null,
            GradingCriteria = type == QuestionType.Essay ? "Rubric" : null,
            MaxWords = type == QuestionType.Essay ? 500 : null,
            ExamTypeId = _bankExamTypeId
        };
        db.Add(q);
        if (audio)
        {
            var a = new QuestionAudio
            {
                QuestionId = q.QuestionId,
                Bucket = "learnanble",
                ObjectKey = $"audio/{q.QuestionId}.mp3",
                OriginalFileName = "q.mp3",
                ContentType = "audio/mpeg",
                SizeBytes = 417
            };
            db.Add(a);
            factory.Storage.Objects[a.ObjectKey] = AudioApiTests.Mp3();
        }

        for (int i = 0; i < count; i++)
        {
            var option = new QuestionOption
            {
                QuestionId = q.QuestionId,
                Content = $"Option {i}",
                IsCorrect = i < correct,
                DisplayOrder = (short)(i + 1)
            };
            db.Add(option);
            if (audio)
            {
                var a = new QuestionOptionAudio
                {
                    OptionId = option.OptionId,
                    Bucket = "learnanble",
                    ObjectKey = $"audio/{option.OptionId}.mp3",
                    OriginalFileName = "o.mp3",
                    ContentType = "audio/mpeg",
                    SizeBytes = 417
                };
                db.Add(a);
                factory.Storage.Objects[a.ObjectKey] = AudioApiTests.Mp3();
            }
        }

        await db.SaveChangesAsync();
        return q;
    }

    private Task<HttpResponseMessage> Select((AppUser User, Guid Subject, Guid Paper, string Tag, Guid Topic) x, params ExamQuestionSelectionModel[] questions) => Send(HttpMethod.Put, $"/exampapers/{x.Paper}/questions", x.User, new SetExamQuestionsRequestModel(questions.ToList()), x.Tag);
    [Theory]
    [InlineData(QuestionType.Single, 2, 1)]
    [InlineData(QuestionType.Multiple, 3, 2)]
    [InlineData(QuestionType.Essay, 0, 0)]
    public async Task Valid_Types_Publish_With_Full_Snapshot_And_Independent_Audio(QuestionType type, int count, int correct)
    {
        var x = await Setup();
        var q = await Bank(x.Topic, type, count, correct);
        var chosen = await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 5));
        Assert.Equal(HttpStatusCode.OK, chosen.StatusCode);
        var json = await Data(chosen);
        var snapshot = json.GetProperty("questions")[0].GetProperty("snapshot");
        Assert.StartsWith("exam/", snapshot.GetProperty("audio").GetProperty("objectKey").GetString());
        Assert.Equal(count, snapshot.GetProperty("options").GetArrayLength());
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var source = await db.Questions.SingleAsync(a => a.QuestionId == q.QuestionId);
        source.Content = "Bank edited later";
        await db.SaveChangesAsync();
        factory.Storage.Objects.Remove($"audio/{q.QuestionId}.mp3");
        var published = await Send(HttpMethod.Patch, $"/exampapers/{x.Paper}/publish", x.User, tag: chosen.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.Equal("Original content", (await Data(published)).GetProperty("questions")[0].GetProperty("snapshot").GetProperty("content").GetString());
        var preview = await Send(HttpMethod.Get, $"/exampapers/{x.Paper}/preview?simulateShuffle=true", x.User);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.True(preview.Headers.CacheControl!.NoStore);
        Assert.True(await db.AuditLogs.AnyAsync(a => a.EntityId == x.Paper && a.Action == "Publish"));
    }

    [Theory]
    [InlineData(QuestionType.Single, 1, 1, true)]
    [InlineData(QuestionType.Single, 2, 2, true)]
    [InlineData(QuestionType.Multiple, 2, 1, true)]
    [InlineData(QuestionType.Essay, 1, 0, true)]
    [InlineData(QuestionType.Essay, 0, 0, false)]
    [InlineData(QuestionType.Single, 2, 1, false)]
    public async Task Note_Violations_Are_Rejected_Without_Selected_Rows(
        QuestionType type,
        int count,
        int correct,
        bool audio
    )
    {
        var x = await Setup();
        var q = await Bank(x.Topic, type, count, correct, audio);
        var response = await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.False(await db.ExamQuestions.AnyAsync(e => e.ExamPaperId == x.Paper));
    }

    [Fact]
    public async Task Missing_One_Option_Audio_Is_Rejected()
    {
        var x = await Setup();
        var q = await Bank(x.Topic);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var option = await db.QuestionOptions.FirstAsync(o => o.QuestionId == q.QuestionId);
        db.Remove(await db.QuestionOptionAudios.SingleAsync(a => a.OptionId == option.OptionId));
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1))).StatusCode);
    }

    [Fact]
    public async Task Batch_Failure_Cleans_Staged_Audio_And_No_Partial_Selection()
    {
        var x = await Setup();
        var good = await Bank(x.Topic);
        var bad = await Bank(x.Topic, QuestionType.Single, 1, 1);
        var before = factory.Storage.Objects.Keys.Where(k => k.StartsWith("exam/")).ToHashSet();
        Assert.Equal(HttpStatusCode.Conflict, (await Select(x, new ExamQuestionSelectionModel(good.QuestionId, 2), new ExamQuestionSelectionModel(bad.QuestionId, 2))).StatusCode);
        Assert.Equal(before.Order(), factory.Storage.Objects.Keys.Where(k => k.StartsWith("exam/")).Order());
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.False(await db.ExamQuestions.AnyAsync(q => q.ExamPaperId == x.Paper));
    }

    [Fact]
    public async Task S3_Copy_Failure_Rolls_Back_And_Retry_Succeeds()
    {
        var x = await Setup();
        var q = await Bank(x.Topic);
        factory.ExamStorage.FailAtCopy = factory.ExamStorage.Copies + 2;
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1))).StatusCode);
        }
        finally
        {
            factory.ExamStorage.FailAtCopy = null;
        }

        Assert.False(factory.Storage.Objects.Keys.Any(k => k.Contains(x.Paper.ToString())));
        Assert.Equal(HttpStatusCode.OK, (await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1))).StatusCode);
    }

    [Fact]
    public async Task Reorder_Points_And_Identical_Put_Preserve_Snapshot_Assets()
    {
        var x = await Setup();
        var a = await Bank(x.Topic);
        var b = await Bank(x.Topic);
        var first = await Select(x, new ExamQuestionSelectionModel(a.QuestionId, 2), new ExamQuestionSelectionModel(b.QuestionId, 3));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        int copies = factory.ExamStorage.Copies;
        var tag = first.Headers.ETag!.ToString();
        var second = await Send(HttpMethod.Put, $"/exampapers/{x.Paper}/questions", x.User, new SetExamQuestionsRequestModel([new ExamQuestionSelectionModel(b.QuestionId, 4), new ExamQuestionSelectionModel(a.QuestionId, 1)]), tag);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(copies, factory.ExamStorage.Copies);
        var data = await Data(second);
        Assert.Equal(b.QuestionId, data.GetProperty("questions")[0].GetProperty("questionId").GetGuid());
        Assert.Equal(5, data.GetProperty("totalScore").GetDecimal());
        var repeat = await Send(HttpMethod.Put, $"/exampapers/{x.Paper}/questions", x.User, new SetExamQuestionsRequestModel([new ExamQuestionSelectionModel(b.QuestionId, 4), new ExamQuestionSelectionModel(a.QuestionId, 1)]), second.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        Assert.Equal(copies, factory.ExamStorage.Copies);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Select(x, new ExamQuestionSelectionModel(a.QuestionId, 2))).StatusCode);
    }

    [Fact]
    public async Task Published_Immutable_New_Version_And_Archive_Preserve_Old_Paper()
    {
        var x = await Setup();
        var q = await Bank(x.Topic);
        var chosen = await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1));
        var published = await Send(HttpMethod.Patch, $"/exampapers/{x.Paper}/publish", x.User, tag: chosen.Headers.ETag!.ToString());
        var tag = published.Headers.ETag!.ToString();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/exampapers/{x.Paper}", x.User, tag: tag)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/exampapers/{x.Paper}", x.User, new ExamPaperRequestModel("A", "Changed"), tag)).StatusCode);
        var version = await Send(HttpMethod.Post, $"/exampapers/{x.Paper}/versions", x.User, tag: tag);
        Assert.Equal(HttpStatusCode.Created, version.StatusCode);
        var next = await Data(version);
        Assert.Equal(2, next.GetProperty("version").GetInt32());
        Assert.NotEqual(x.Paper, next.GetProperty("examPaperId").GetGuid());
        var deleted = await Send(HttpMethod.Delete, $"/exampapers/{next.GetProperty("examPaperId").GetGuid()}", x.User, tag: version.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal("Exam paper deleted successfully", (await deleted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/exampapers/{x.Paper}/preview", x.User)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Patch, $"/exampapers/{x.Paper}/archive", x.User, tag: tag)).StatusCode);
    }

    [Fact]
    public async Task Publish_Gates_Empty_And_Pass_Score_But_Allows_Incomplete_Draft()
    {
        var x = await Setup(5);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Patch, $"/exampapers/{x.Paper}/publish", x.User, tag: x.Tag)).StatusCode);
        var q = await Bank(x.Topic);
        var chosen = await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 2));
        Assert.Equal(HttpStatusCode.OK, chosen.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Patch, $"/exampapers/{x.Paper}/publish", x.User, tag: chosen.Headers.ETag!.ToString())).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Lecturer)]
    public async Task Non_Author_Roles_Cannot_Read_Paper_Snapshot(UserRole role)
    {
        var x = await Setup();
        var user = await User(role);
        Assert.Equal(role == UserRole.Lecturer ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/exampapers/{x.Paper}", user)).StatusCode);
        Assert.Equal(role == UserRole.Lecturer ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/exampapers/{x.Paper}/preview", user)).StatusCode);
    }

    [Fact]
    public async Task Foreign_University_And_Wrong_Subject_Cannot_Be_Selected()
    {
        var x = await Setup();
        var foreign = await User(foreign: true);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/exampapers/{x.Paper}", foreign)).StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync(t => t.SubjectId != db.Topics.Single(t => t.TopicId == x.Topic).SubjectId);
        var q = await Bank(topic.TopicId);
        Assert.Equal(HttpStatusCode.BadRequest, (await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1))).StatusCode);
    }

    [Fact]
    public async Task Missing_IfMatch_Duplicate_And_Negative_Scores_Are_Rejected()
    {
        var x = await Setup();
        var q = await Bank(x.Topic);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, $"/exampapers/{x.Paper}/questions", x.User, new SetExamQuestionsRequestModel([new ExamQuestionSelectionModel(q.QuestionId, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1), new ExamQuestionSelectionModel(q.QuestionId, 2))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Select(x, new ExamQuestionSelectionModel(q.QuestionId, -1))).StatusCode);
    }

    [Theory]
    [InlineData("null-list")]
    [InlineData("null-entry")]
    [InlineData("too-many")]
    [InlineData("fractional-score")]
    [InlineData("empty-id")]
    public async Task Malformed_Question_Batches_Return_400_And_Preserve_Draft(string scenario)
    {
        var x = await Setup();
        var question = await Bank(x.Topic);
        var selected = await Select(x, new ExamQuestionSelectionModel(question.QuestionId, 2));
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        var tag = selected.Headers.ETag!.ToString();
        var copies = factory.ExamStorage.Copies;
        object? []? entries = scenario switch
        {
            "null-list" => null,
            "null-entry" => [null ],
            "too-many" => Enumerable.Range(0, 101).Select(_ => (object? )new { questionId = Guid.NewGuid(), maxScore = 1m }).ToArray(),
            "fractional-score" => [new
            {
                questionId = question.QuestionId,
                maxScore = 1.001m
            }

            ],
            _ => [new
            {
                questionId = Guid.Empty,
                maxScore = 1m
            }

            ]
        };
        var rejected = await Send(HttpMethod.Put, $"/exampapers/{x.Paper}/questions", x.User, new { questions = entries }, tag);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var current = await Send(HttpMethod.Get, $"/exampapers/{x.Paper}", x.User);
        Assert.Equal(tag, current.Headers.ETag!.ToString());
        var rows = (await Data(current)).GetProperty("questions");
        Assert.Equal(1, rows.GetArrayLength());
        Assert.Equal(question.QuestionId, rows[0].GetProperty("questionId").GetGuid());
        Assert.Equal(2m, rows[0].GetProperty("maxScore").GetDecimal());
        Assert.Equal(copies, factory.ExamStorage.Copies);
    }

    [Fact]
    public async Task Only_Staff_Writes_Their_University_Exam_Types()
    {
        var admin = await User(UserRole.Staff);
        var request = new ExamTypeRequestModel(Guid.NewGuid().ToString("N"), "Final");
        Assert.Equal(HttpStatusCode.Created, (await Send(HttpMethod.Post, "/examtypes", admin, request)).StatusCode);
        var system = await User(UserRole.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/examtypes", system, request)).StatusCode);
    }

    [Fact]
    public async Task Referenced_Option_Cannot_Be_Deleted_And_Activation_Uses_Note_Rules()
    {
        var x = await Setup();
        var q = await Bank(x.Topic);
        await Select(x, new ExamQuestionSelectionModel(q.QuestionId, 1));
        var lecturer = x.User;
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var option = await db.QuestionOptions.FirstAsync(o => o.QuestionId == q.QuestionId);
        var count = factory.Storage.Deletes;
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/questionoptions/{option.OptionId}", lecturer)).StatusCode);
        Assert.Equal(count, factory.Storage.Deletes);
        var essay = await Bank(x.Topic, QuestionType.Essay, 0, 0);
        var row = await db.Questions.SingleAsync(q => q.QuestionId == essay.QuestionId);
        row.Status = QuestionStatus.Draft;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Patch, $"/questions/{essay.QuestionId}/activate", lecturer)).StatusCode);
        var bad = await Bank(x.Topic, QuestionType.Single, 1, 1);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Patch, $"/questions/{bad.QuestionId}/activate", lecturer)).StatusCode);
    }

    [Fact]
    public async Task Available_Questions_Filter_Eligibility_Before_Paging()
    {
        var setup = await Setup();
        var first = await Bank(setup.Topic, QuestionType.Essay, 0, 0);
        var second = await Bank(setup.Topic, QuestionType.Essay, 0, 0);
        var invalid = await Bank(setup.Topic, QuestionType.Essay, 0, 0, false);
        var marker = Guid.NewGuid().ToString("N");
        await using (var context = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var ids = new[]
            {
                first.QuestionId,
                second.QuestionId,
                invalid.QuestionId
            };
            var questions = await context.Questions.Where(question => ids.Contains(question.QuestionId)).ToListAsync();
            foreach (var question in questions)
            {
                question.Content = marker;
            }

            await context.SaveChangesAsync();
        }

        var path = $"/exampapers/{setup.Paper}/available-questions?search={marker}&pageSize=1";
        var pageOne = await Send(HttpMethod.Get, path, setup.User);
        Assert.Equal(HttpStatusCode.OK, pageOne.StatusCode);
        var firstPage = await Data(pageOne);
        Assert.Equal(2, firstPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, firstPage.GetProperty("items").GetArrayLength());
        Assert.True(firstPage.GetProperty("items")[0].GetProperty("eligible").GetBoolean());
        var secondPage = await Data(await Send(HttpMethod.Get, path + "&pageNumber=2", setup.User));
        Assert.NotEqual(firstPage.GetProperty("items")[0].GetProperty("questionId").GetGuid(), secondPage.GetProperty("items")[0].GetProperty("questionId").GetGuid());
        var all = await Data(await Send(HttpMethod.Get, path + "&eligibleOnly=false", setup.User));
        Assert.Equal(3, all.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task LegacyPublishedSnapshotWithAudioHintStillPreviewsWithoutRewritingStoredJson()
    {
        var setup = await Setup();
        var question = await Bank(setup.Topic);
        var selected = await Select(setup, new ExamQuestionSelectionModel(question.QuestionId, 2));
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        var published = await Send(HttpMethod.Patch, $"/exampapers/{setup.Paper}/publish", setup.User, tag: selected.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var row = await db.ExamQuestions.SingleAsync(item => item.ExamPaperId == setup.Paper);
        var legacy = System.Text.Json.Nodes.JsonNode.Parse(row.QuestionSnapshot)!.AsObject();
        legacy["audioHintText"] = "A hint captured by the previous backend version.";
        row.QuestionSnapshot = legacy.ToJsonString();
        await db.SaveChangesAsync();
        var originalJson = row.QuestionSnapshot;
        var preview = await Send(HttpMethod.Get, $"/exampapers/{setup.Paper}/preview", setup.User);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var snapshot = (await Data(preview)).GetProperty("questions")[0].GetProperty("snapshot");
        Assert.Equal("Original content", snapshot.GetProperty("content").GetString());
        Assert.False(snapshot.TryGetProperty("audioHintText", out _));
        await db.Entry(row).ReloadAsync();
        Assert.Equal(originalJson, row.QuestionSnapshot);
    }
}
