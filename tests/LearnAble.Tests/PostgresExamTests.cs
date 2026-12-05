using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.DTOs;
using Moq;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.API.Models.RequestModel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class PostgresExamFactAttribute : FactAttribute
{
    public PostgresExamFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")))
        {
            Skip = "Optional PostgreSQL integration check: configure a migrated disposable learnable_exam_check_* database.";
        }
    }
}

public sealed class PostgresExamTests
{
    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var b = new NpgsqlConnectionStringBuilder(connection);
        if (b.Host is not ("127.0.0.1" or "localhost") || b.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Integration tests accept only a disposable local learnable_exam_check_* database.");
        }

        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
    }

    private sealed record Scope(Guid? UniversityId, bool IsSystemAdministrator = false) : IUniversityContext;
    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return result.GetProperty("data");
    }

    [PostgresExamFact]
    public async Task Real_Postgres_Authoring_Reorder_Xmin_And_Race()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var client = factory.CreateClient();
        await using var db = new LearnAbleDbContext(options);
        var topic = await db.Topics.FirstAsync();
        var subject = await db.Subjects.SingleAsync(s => s.SubjectId == topic.SubjectId);
        var semester = await db.Semesters.FirstAsync(s => s.UniversityId == subject.UniversityId);
        var user = new AppUser
        {
            UserCode = Guid.NewGuid().ToString("N")[..15],
            Email = $"{Guid.NewGuid():N}@example.com",
            Role = UserRole.Lecturer,
            UniversityId = subject.UniversityId,
            Status = UserStatus.Active
        };
        var type = new ExamType { UniversityId = (await db.Universities.FirstAsync()).UniversityId,
            Code = Guid.NewGuid().ToString("N"),
            Name = "Postgres check"
        };
        db.AddRange(user, type);
        await db.SaveChangesAsync();
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer && u.UniversityId == subject.UniversityId);
        async Task<Question> Bank()
        {
            var q = new Question
            {
                CreatedBy = user.UserId,
                TopicId = topic.TopicId,
                Status = QuestionStatus.Active,
                QuestionType = QuestionType.Essay,
                Content = "Frozen Essay",
                ReferenceAnswer = "Answer",
                MaxWords = 200,
                ExamTypeId = type.ExamTypeId
            };
            var audio = new QuestionAudio
            {
                QuestionId = q.QuestionId,
                Bucket = "learnanble",
                ObjectKey = $"audio/pg-{q.QuestionId}.mp3",
                OriginalFileName = "q.mp3",
                ContentType = "audio/mpeg",
                SizeBytes = 417
            };
            factory.Storage.Objects[audio.ObjectKey] = AudioApiTests.Mp3();
            db.AddRange(q, audio);
            await db.SaveChangesAsync();
            return q;
        }

        var a = await Bank();
        var b = await Bank();
        var token = new JwtService(Microsoft.Extensions.Options.Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 })).GenerateAccessToken(user.UserId, user.FullName, user.Email, "Lecturer", user.UniversityId);
        async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? tag = null)
        {
            using var request = new HttpRequestMessage(method, "/api/v1" + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body != null)
            {
                request.Content = JsonContent.Create(body);
            }

            if (tag != null)
            {
                request.Headers.TryAddWithoutValidation("If-Match", tag);
            }

            return await client.SendAsync(request);
        }

        var created = await Send(HttpMethod.Post, "/examsubjects", new ExamSubjectRequestModel(subject.SubjectId, type.ExamTypeId, semester.SemesterId, "Postgres exam", Purpose: "Practice"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var parent = (await Data(created)).GetProperty("examSubjectId").GetGuid();
        // Preserve the migrated legacy publish/version workflow under owner-scoped authoring.
        (await db.ExamSubjects.FindAsync(parent))!.RequiresSealing = false;
        await db.SaveChangesAsync();
        var paper = await Send(HttpMethod.Post, $"/examsubjects/{parent}/papers", new ExamPaperRequestModel("A", "Postgres paper"));
        Assert.Equal(HttpStatusCode.Created, paper.StatusCode);
        var id = (await Data(paper)).GetProperty("examPaperId").GetGuid();
        var initial = paper.Headers.ETag!.ToString();
        var selected = await Send(HttpMethod.Put, $"/exampapers/{id}/questions", new SetExamQuestionsRequestModel([new(a.QuestionId, 1), new(b.QuestionId, 2)]), initial);
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        Assert.NotEqual(initial, selected.Headers.ETag!.ToString());
        var reorder = await Send(HttpMethod.Put, $"/exampapers/{id}/questions", new SetExamQuestionsRequestModel([new(b.QuestionId, 2), new(a.QuestionId, 1)]), selected.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);
        Assert.Equal(b.QuestionId, (await Data(reorder)).GetProperty("questions")[0].GetProperty("questionId").GetGuid());
        var tag = reorder.Headers.ETag!.ToString();
        var race = await Task.WhenAll(Send(HttpMethod.Put, $"/exampapers/{id}", new ExamPaperRequestModel("A", "Race 1"), tag), Send(HttpMethod.Put, $"/exampapers/{id}", new ExamPaperRequestModel("A", "Race 2"), tag));
        Assert.True(race.Count(r => r.StatusCode == HttpStatusCode.OK) == 1 && race.Count(r => r.StatusCode == HttpStatusCode.PreconditionFailed) == 1, "Race statuses: " + string.Join(",", race.Select(r => (int)r.StatusCode)));
        var fresh = await Send(HttpMethod.Get, $"/exampapers/{id}");
        // Inject a database FK/concurrency failure after the audio copy, then verify full rollback.
        var doomed = await Bank();
        var existingKeys = factory.Storage.Objects.Keys.Where(k => k.StartsWith("exam/")).Order().ToArray();
        factory.ExamStorage.AfterCopy = () =>
        {
            using var competing = new LearnAbleDbContext(options);
            var row = competing.Questions.Single(q => q.QuestionId == doomed.QuestionId);
            competing.Remove(row);
            competing.SaveChanges();
        };
        HttpResponseMessage failed;
        try
        {
            failed = await Send(HttpMethod.Put, $"/exampapers/{id}/questions", new SetExamQuestionsRequestModel([new(doomed.QuestionId, 1)]), fresh.Headers.ETag!.ToString());
        }
        finally
        {
            factory.ExamStorage.AfterCopy = null;
        }

        var diagnostic = (await failed.Content.ReadAsStringAsync()).Split('\n')[0];
        if (System.Text.RegularExpressions.Regex.IsMatch(diagnostic, "password|bearer|authorization|connection", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            diagnostic = "redacted";
        }

        Assert.True(failed.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed, "Injected failure: " + (int)failed.StatusCode + " " + diagnostic[..Math.Min(250, diagnostic.Length)]);
        Assert.Equal(existingKeys, factory.Storage.Objects.Keys.Where(k => k.StartsWith("exam/")).Order().ToArray());
        fresh = await Send(HttpMethod.Get, $"/exampapers/{id}");
        Assert.Equal(2, (await Data(fresh)).GetProperty("questions").GetArrayLength());
        var published = await Send(HttpMethod.Patch, $"/exampapers/{id}/publish", tag: fresh.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        var version = await Send(HttpMethod.Post, $"/exampapers/{id}/versions", tag: published.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.Created, version.StatusCode);
        Assert.Equal(2, (await Data(version)).GetProperty("version").GetInt32());
        await using var scoped = new LearnAbleDbContext(options, new Scope(subject.UniversityId));
        Assert.True(await scoped.AuditLogs.AnyAsync(x => x.EntityId == id && x.Action == "Publish"));
        var foreign = await db.Universities.FirstAsync(u => u.UniversityId != subject.UniversityId);
        await using var foreignDb = new LearnAbleDbContext(options, new Scope(foreign.UniversityId));
        Assert.False(await foreignDb.ExamPapers.AnyAsync(p => p.ExamPaperId == id));
        Assert.False(await foreignDb.AuditLogs.AnyAsync(x => x.EntityId == id));
    }

    [PostgresExamFact]
    public async Task Real_Postgres_Full_Erd_Columns_And_Duration_Constraint()
    {
        var options = Options();
        await using var db = new LearnAbleDbContext(options);
        if (!await db.ExamTypes.AnyAsync())
        {
            db.Add(new ExamType { UniversityId = (await db.Universities.FirstAsync()).UniversityId, Code = Guid.NewGuid().ToString("N"), Name = "Constraint fixture" });
            await db.SaveChangesAsync();
        }

        await using var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync();
        // CHECK constraints are tested in a transaction; successful or failed probes never persist.
        foreach (var sql in new[]
        {
            "INSERT INTO exam_subject(exam_subject_id,subject_id,exam_type_id,semester_id,created_by,name,duration_minutes,pass_score,shuffle_questions,shuffle_options,scoring_policy,camera_required,camera_unavailable_policy,recording_retention_days,max_attempts,status,created_at,updated_at) SELECT gen_random_uuid(),s.subject_id,t.exam_type_id,m.semester_id,u.user_id,'invalid',0,0,false,false,'AllOrNothing',false,'Block',0,1,'Draft',now(),now() FROM subject s CROSS JOIN exam_type t CROSS JOIN semester m CROSS JOIN app_user u LIMIT 1;"
        }

        )
        {
            await using var tx = await connection.BeginTransactionAsync();
            await using var cmd = new NpgsqlCommand(sql, connection, tx);
            var error = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
            Assert.Equal("23514", error.SqlState);
            await tx.RollbackAsync();
        }

        // xmin is a system column, not an extra user-defined ERD field.
        var columns = await db.Database.SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name='exam_subject'").ToListAsync();
        Assert.Equal(22, columns.Count);
        Assert.DoesNotContain("xmin", columns);
        var schema = await db.Database.SqlQueryRaw<string>("SELECT table_name || '.' || column_name AS \"Value\" FROM information_schema.columns WHERE table_schema='public'").ToListAsync();
        foreach (var removed in new[]
        {
            "curriculum.total_credits",
            "student_profile.current_semester",
            "topic.display_order",
            "university.website",
            "university.primary_color",
            "university.timezone",
            "question.audio_hint_text",
            "question.source_type",
            "exam_subject.feedback_policy"
        }

        )
        {
            Assert.DoesNotContain(removed, schema);
        }

        Assert.Contains("question.question_type", schema);
        Assert.Contains("exam_question.question_snapshot", schema);
        Assert.DoesNotContain("app_user.is_super_admin", schema);
        foreach (var expected in new[]
        {
            ("exam_type", 5),
            ("exam_paper", 8),
            ("exam_question", 6),
            ("audit_log", 7)
        }

        )
        {
            var names = await db.Database.SqlQuery<string>($"SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name={expected.Item1}").ToListAsync();
            Assert.Equal(expected.Item2, names.Count);
            Assert.DoesNotContain("xmin", names);
        }
    }

    private static AuthService RotationService(LearnAbleDbContext context, string? fixedToken = null)
    {
        IJwtService jwt = new JwtService(Microsoft.Extensions.Options.Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        if (fixedToken is not null)
        {
            var mock = new Mock<IJwtService>();
            mock.Setup(service => service.GenerateRefreshToken()).Returns(fixedToken);
            mock.Setup(service => service.GenerateAccessToken(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<bool>())).Returns("access-token");
            jwt = mock.Object;
        }

        return new AuthService(new AuthenticationRepository<AppUser>(context), new RefreshTokenRepository(context), jwt, Microsoft.Extensions.Options.Options.Create(new JwtSettings { AccessTokenExpiryMinutes = 60, RefreshTokenExpiryDays = 7 }));
    }

    [PostgresExamFact]
    public async Task Concurrent_Refresh_Consumes_Old_Token_Exactly_Once()
    {
        var options = Options();
        await using var setup = new LearnAbleDbContext(options);
        var user = await setup.AppUsers.FirstAsync(account => account.Status == UserStatus.Active);
        var token = new RefreshToken
        {
            UserId = user.UserId,
            Token = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        setup.Add(token);
        await setup.SaveChangesAsync();
        await using var first = new LearnAbleDbContext(options);
        await using var second = new LearnAbleDbContext(options);
        var results = await Task.WhenAll(RotationService(first).RefreshTokenAsync(new RefreshTokenRequest(token.Token)), RotationService(second).RefreshTokenAsync(new RefreshTokenRequest(token.Token)));
        Assert.Single(results.Where(result => result is not null));
        await setup.Entry(token).ReloadAsync();
        Assert.True(token.IsRevoked);
        var replacement = results.Single(result => result is not null)!;
        Assert.True(await setup.RefreshTokens.AnyAsync(row => row.Token == replacement.RefreshToken && !row.IsRevoked));
    }

    [PostgresExamFact]
    public async Task Failed_Refresh_Insertion_Rolls_Back_Old_Token_Revocation()
    {
        var options = Options();
        await using var setup = new LearnAbleDbContext(options);
        var user = await setup.AppUsers.FirstAsync(account => account.Status == UserStatus.Active);
        var token = new RefreshToken
        {
            UserId = user.UserId,
            Token = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        var collision = new RefreshToken
        {
            UserId = user.UserId,
            Token = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        setup.AddRange(token, collision);
        await setup.SaveChangesAsync();
        await using (var operation = new LearnAbleDbContext(options))
        {
            var exception = await Assert.ThrowsAsync<RepositoryException>(() => RotationService(operation, collision.Token).RefreshTokenAsync(new RefreshTokenRequest(token.Token)));
            Assert.Equal(PersistenceFailure.UniqueConstraint, exception.Failure);
        }

        await setup.Entry(token).ReloadAsync();
        Assert.False(token.IsRevoked);
    }

    [PostgresExamFact]
    public async Task Stale_Draft_Edit_Still_Invalidates_A_New_Approval()
    {
        var options = Options();
        await using var editor = new LearnAbleDbContext(options);
        var topic = await editor.Topics.Include(item => item.Subject).FirstAsync();
        var lecturer = await editor.AppUsers.FirstAsync(user => user.Role == UserRole.Lecturer && user.UniversityId == topic.Subject.UniversityId);
        var question = new Question
        {
            TopicId = topic.TopicId,
            CreatedBy = lecturer.UserId,
            CreatorRole = UserRole.Lecturer,
            Content = "Question being edited",
            Status = QuestionStatus.Draft,
            ExamTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId
        };
        var option = new QuestionOption
        {
            QuestionId = question.QuestionId,
            Content = "Original choice",
            DisplayOrder = 1,
            IsCorrect = true
        };
        editor.AddRange(question, option);
        await editor.SaveChangesAsync();
        // Another request approves after this editor has already loaded the Draft question.
        await using (var approver = new LearnAbleDbContext(options))
        {
            var row = await approver.Questions.SingleAsync(item => item.QuestionId == question.QuestionId);
            row.Status = QuestionStatus.Active;
            await approver.SaveChangesAsync();
        }

        var service = new QuestionOptionService(new QuestionOptionRepository(editor), new QuestionRepository(editor), Mock.Of<IQuestionAudioService>(), new ExamAuthoringRepository(editor));
        Assert.True(await service.UpdateAsync(option.OptionId, new UpdateQuestionOptionRequest("Updated choice", true, 1)));
        await editor.Entry(question).ReloadAsync();
        Assert.Equal(QuestionStatus.Draft, question.Status);
    }
}
