using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LearningAssistantTests
{
    [Fact]
    public async Task Delete_all_hides_owned_history_preserves_other_owners_and_daily_usage()
    {
        await using var f = new Fixture(); await f.Init();
        var first = await f.Create();
        var second = await f.Create();
        await f.Service.AskAsync(first.ConversationId, new("Explain", "course_only"), default);
        var otherStudent = new AssistantConversation
        {
            StudentId = Guid.NewGuid(), UniversityId = f.Subject.UniversityId, SubjectId = f.Subject.SubjectId
        };
        var otherUniversity = new AssistantConversation
        {
            StudentId = f.Student.UserId, UniversityId = Guid.NewGuid(), SubjectId = f.Subject.SubjectId
        };
        f.Db.AddRange(otherStudent, otherUniversity);
        await f.Db.SaveChangesAsync();

        await f.Service.DeleteAllAsync(default);

        Assert.Empty(await f.Service.ListAsync(f.Subject.SubjectId, 1, 100, default));
        foreach (var id in new[] { first.ConversationId, second.ConversationId })
        {
            Assert.Equal(AssistantError.NotFound, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
                f.Service.HistoryAsync(id, 1, 20, default))).Error);
        }
        Assert.Null(otherStudent.DeletedAt);
        Assert.Null(otherUniversity.DeletedAt);
        Assert.Equal(1, await f.Repository.CountDailyTurnsAsync(f.Student.UserId, f.Subject.UniversityId,
            new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero), default));
        await f.Service.DeleteAllAsync(default);
        Assert.Equal(2, await f.Db.Set<AssistantConversation>().CountAsync(c => c.DeletedAt != null));
    }

    [Fact]
    public async Task Delete_all_rejects_non_student_without_changing_history()
    {
        await using var f = new Fixture(); await f.Init();
        var conversation = await f.Create();
        f.Actor.SetupGet(a => a.Role).Returns("Lecturer");
        Assert.Equal(AssistantError.Forbidden, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.DeleteAllAsync(default))).Error);
        Assert.Null((await f.Db.Set<AssistantConversation>().SingleAsync(c => c.Id == conversation.ConversationId)).DeletedAt);
    }

    [Fact]
    public async Task Increased_default_daily_budget_allows_turn_1000_and_rejects_1001()
    {
        await using var f = new Fixture(); await f.Init();
        var conversation = await f.Create();
        Assert.Equal(1000, f.Settings.MaxDailyTurns);
        f.Db.AddRange(Enumerable.Range(0, 999).Select(_ => new AssistantMessage
        {
            ConversationId = conversation.ConversationId, Role = "user", Content = "Previous question", Status = "completed"
        }));
        await f.Db.SaveChangesAsync();
        await f.Service.AskAsync(conversation.ConversationId, new("Explain", "course_only"), default);
        Assert.Equal(AssistantError.RateLimited, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.AskAsync(conversation.ConversationId, new("Again", "course_only"), default))).Error);
        f.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Speech_text_requires_current_sources_and_conversation_owner()
    {
        await using var f = new Fixture(); await f.Init();
        var conversation = await f.Create();
        var answer = await f.Service.AskAsync(conversation.ConversationId, new("Explain Factory Method", "course_only"), default);
        Assert.Equal(answer.Answer, await f.Service.GetSpeechTextAsync(conversation.ConversationId, answer.MessageId, default));
        f.Material.Revision = Guid.NewGuid();
        await f.Db.SaveChangesAsync();
        Assert.Equal(AssistantError.NotReady, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.GetSpeechTextAsync(conversation.ConversationId, answer.MessageId, default))).Error);
        f.Actor.SetupGet(a => a.UserId).Returns(Guid.NewGuid());
        Assert.Equal(AssistantError.NotFound, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.GetSpeechTextAsync(conversation.ConversationId, answer.MessageId, default))).Error);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public LearnAbleDbContext Db { get; } = new(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public Mock<IUniversityAccessContext> Actor { get; } = new();
        public Mock<IAssistantModelClient> Model { get; } = new(MockBehavior.Strict);
        public Mock<IExternalSearchService> Web { get; } = new(MockBehavior.Strict);
        public Mock<ILogger<LearningAssistantService>> Logger { get; } = new();
        public LearningAssistantSettings Settings { get; } = new()
        {
            Model = "test-model", EmbeddingModel = "fixture", EmbeddingDimensions = 2, WebEnabled = true,
            TrustedDomains = new[] { "example.edu" }
        };
        public StudentProfile Student { get; private set; } = null!;
        public Subject Subject { get; private set; } = null!;
        public LearningMaterial Material { get; private set; } = null!;
        public KnowledgeChunk Chunk { get; private set; } = null!;
        public AssistantRepository Repository => new(Db);
        public LearningAssistantService Service => new(Repository, Actor.Object, new CourseKnowledgeRetriever(Repository, Options.Create(Settings)),
            Model.Object, Web.Object, Options.Create(Settings), Logger.Object);
        public async Task Init()
        {
            await Db.Database.EnsureCreatedAsync();
            Student = await Db.StudentProfiles.Include(s => s.AppUser).FirstAsync();
            Subject = await Db.Subjects.FirstAsync(s => s.UniversityId == Student.AppUser.UniversityId);
            if (!await Db.CurriculumSubjects.AnyAsync(c => c.CurriculumId == Student.CurriculumId && c.SubjectId == Subject.SubjectId))
                Db.Add(new CurriculumSubject { CurriculumId = Student.CurriculumId, SubjectId = Subject.SubjectId });
            var topic = await Db.Topics.FirstAsync(t => t.SubjectId == Subject.SubjectId);
            Material = new LearningMaterial
            {
                UniversityId = Subject.UniversityId,
                TopicId = topic.TopicId,
                UploadedBy = (await Db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer)).UserId,
                Title = "Factory Method",
                Revision = Guid.NewGuid(),
                Status = MaterialStatus.Published,
                IndexingStatus = IndexingStatus.Completed
            };
            Chunk = new KnowledgeChunk
            {
                UniversityId = Subject.UniversityId,
                SubjectId = Subject.SubjectId,
                Material = Material,
                MaterialId = Material.MaterialId,
                DocumentVersion = Material.Revision,
                Content = "Factory Method delegates object creation to subclasses.",
                EmbeddingModel = "fixture",
                Embedding = new float[] { 1, 0 },
                IsPublished = true,
                SlideNumber = 18,
                PageNumber = 24
            };
            Db.Add(Chunk); await Db.SaveChangesAsync();
            Actor.SetupGet(a => a.UserId).Returns(Student.UserId);
            Actor.SetupGet(a => a.UniversityId).Returns(Subject.UniversityId);
            Actor.SetupGet(a => a.Role).Returns("Student");
            Model.Setup(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new AssistantEmbedding(new float[] { 1, 0 }, 5));
            Model.Setup(m => m.GenerateAsync(It.IsAny<AssistantModelInput>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((AssistantModelInput input, CancellationToken _) => new AssistantGeneration(
                    input.Evidence.GroupBy(e => e.Source.Type).Select(g => new AssistantPassage(g.Key, "Factory Method delegates object creation.", g.Select(e => e.Source.Id).ToList())).ToList(), true, 50, 20));
        }
        public Task<AssistantConversationDto> Create() => Service.CreateAsync(new(Subject.SubjectId), default);
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task Curriculum_authorization_and_course_citations_are_persisted()
    {
        await using var f = new Fixture(); await f.Init();
        var conversation = await f.Create();
        var response = await f.Service.AskAsync(conversation.ConversationId, new("Explain Factory Method", "course_only"), default);
        Assert.Equal("supported", response.EvidenceStatus);
        var source = Assert.Single(response.Sources);
        Assert.Equal(f.Material.MaterialId, source.MaterialId);
        Assert.Equal(18, source.SlideNumber); Assert.Equal(24, source.PageNumber);
        Assert.DoesNotContain("s3", source.Url);
        Assert.False(response.UsedWebSearch);
        f.Web.VerifyNoOtherCalls();
        Assert.Equal(2, await f.Db.Set<AssistantMessage>().CountAsync());
        Assert.Single(await f.Db.Set<AssistantCitation>().ToListAsync());
        Assert.All(await f.Db.Set<AssistantMessage>().ToListAsync(), m => Assert.Equal("completed", m.Status));
    }

    [Fact]
    public async Task Curriculum_removal_revokes_chat_history_and_delete()
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create();
        f.Db.RemoveRange(await f.Db.CurriculumSubjects.Where(x => x.CurriculumId == f.Student.CurriculumId && x.SubjectId == f.Subject.SubjectId).ToListAsync());
        await f.Db.SaveChangesAsync();
        Assert.Equal(AssistantError.Forbidden, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.AskAsync(c.ConversationId, new("Question"), default))).Error);
        Assert.Equal(AssistantError.Forbidden, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.HistoryAsync(c.ConversationId, 1, 20, default))).Error);
        Assert.Equal(AssistantError.Forbidden, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.DeleteAsync(c.ConversationId, default))).Error);
        f.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Other_student_and_foreign_university_cannot_read_conversation()
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create();
        f.Actor.SetupGet(a => a.UserId).Returns(Guid.NewGuid());
        Assert.Equal(AssistantError.NotFound, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.HistoryAsync(c.ConversationId, 1, 20, default))).Error);
        f.Actor.SetupGet(a => a.UserId).Returns(f.Student.UserId);
        f.Actor.SetupGet(a => a.UniversityId).Returns(Guid.NewGuid());
        Assert.Equal(AssistantError.NotFound, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.DeleteAsync(c.ConversationId, default))).Error);
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("stale")]
    [InlineData("wrong_subject")]
    [InlineData("unpublished")]
    [InlineData("wrong_model")]
    public async Task Retrieval_filters_invalid_chunks_before_generation(string kind)
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create();
        switch (kind)
        {
            case "draft": f.Material.Status = MaterialStatus.Draft; break;
            case "stale": f.Material.Revision = Guid.NewGuid(); break;
            case "wrong_subject": f.Chunk.SubjectId = Guid.NewGuid(); break;
            case "unpublished": f.Chunk.IsPublished = false; break;
            case "wrong_model": f.Chunk.EmbeddingModel = "another-model"; break;
        }
        await f.Db.SaveChangesAsync();
        var answer = await f.Service.AskAsync(c.ConversationId, new("Explain", "course_only"), default);
        Assert.Equal("insufficient", answer.EvidenceStatus); Assert.Empty(answer.Sources);
        f.Model.Verify(m => m.GenerateAsync(It.IsAny<AssistantModelInput>(), It.IsAny<CancellationToken>()), Times.Never);
        f.Web.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Auto_falls_back_to_public_query_without_private_material()
    {
        await using var f = new Fixture(); await f.Init(); f.Chunk.IsPublished = false; await f.Db.SaveChangesAsync();
        var external = new AssistantEvidence(new("web_0", "external_web", "Official docs", "https://example.edu/patterns", RetrievedAt: DateTimeOffset.UtcNow), "Factory Method explanation", 1);
        f.Web.Setup(w => w.SearchAsync("Factory Method", It.IsAny<CancellationToken>())).ReturnsAsync(new AssistantSearchResult(new[] { external }, 30, 10));
        var c = await f.Create();
        var result = await f.Service.AskAsync(c.ConversationId, new("Explain", "auto", PublicSearchQuery: "Factory Method"), default);
        Assert.True(result.UsedWebSearch); Assert.Equal("partial", result.EvidenceStatus);
        Assert.Equal("external_web", Assert.Single(result.Sources).Type);
        Assert.Contains("nguồn bên ngoài", result.Answer);
        f.Web.Verify(w => w.SearchAsync("Factory Method", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Web_failure_preserves_course_answer_and_discloses_limitation()
    {
        await using var f = new Fixture(); await f.Init();
        f.Web.Setup(w => w.SearchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LearningAssistantException(AssistantError.Unavailable, "safe error"));
        var c = await f.Create();
        var result = await f.Service.AskAsync(c.ConversationId, new("Explain", "web_enabled", PublicSearchQuery: "Factory Method"), default);
        Assert.Single(result.Sources); Assert.Single(result.Limitations);
        Assert.False(result.UsedWebSearch);
        Assert.Contains(await f.Db.Set<AssistantToolInvocation>().ToListAsync(), t => t.SanitizedErrorCode == "search_unavailable");
    }

    [Theory]
    [InlineData(false, true, "Triết học Mác", "Tìm kiếm web chưa được bật trên hệ thống.")]
    [InlineData(true, false, "Triết học Mác", "Hệ thống chưa cấu hình danh sách nguồn web được phép.")]
    [InlineData(true, true, null, "Nhập chủ đề công khai vào ô tìm kiếm web để tra cứu.")]
    public async Task Web_search_explains_which_requirement_is_missing(
        bool enabled, bool trustedDomainsConfigured, string? publicQuery, string expectedLimitation)
    {
        await using var f = new Fixture(); await f.Init();
        f.Settings.WebEnabled = enabled;
        if (!trustedDomainsConfigured) f.Settings.TrustedDomains = Array.Empty<string>();
        f.Chunk.IsPublished = false;
        await f.Db.SaveChangesAsync();
        var conversation = await f.Create();

        var result = await f.Service.AskAsync(conversation.ConversationId,
            new("Triết học Mác là gì", publicQuery is null ? "auto" : "web_enabled", PublicSearchQuery: publicQuery), default);

        Assert.False(result.UsedWebSearch);
        Assert.Equal(expectedLimitation, Assert.Single(result.Limitations));
        f.Web.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Opted_in_web_search_extracts_only_the_current_question_after_course_retrieval_misses()
    {
        await using var f = new Fixture(); await f.Init();
        var conversation = await f.Create();
        await f.Service.AskAsync(conversation.ConversationId, new("Private past question", "course_only"), default);
        f.Chunk.IsPublished = false;
        await f.Db.SaveChangesAsync();

        const string question = "Bạn giải thích Triết học Mác là gì được không?";
        const string topic = "Triết học Mác";
        var source = new AssistantEvidence(new("web_0", "external_web", "Source", "https://example.edu/topic"), topic, 1);
        f.Model.Setup(m => m.ExtractPublicTopicAsync(question, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantPublicTopic(topic, 7, 3));
        f.Web.Setup(w => w.SearchAsync(topic, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantSearchResult(new[] { source }, 11, 13));

        var result = await f.Service.AskAsync(conversation.ConversationId, new(question, "web_enabled"), default);

        Assert.True(result.UsedWebSearch);
        Assert.Equal("external_web", Assert.Single(result.Sources).Type);
        Assert.Equal(78, result.Usage.InputTokens);
        Assert.Equal(36, result.Usage.OutputTokens);
        f.Model.Verify(m => m.ExtractPublicTopicAsync(question, It.IsAny<CancellationToken>()), Times.Once);
        f.Web.Verify(w => w.SearchAsync(topic, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("auto", "Triết học Mác là gì?", false)]
    [InlineData("course_only", "Triết học Mác là gì?", false)]
    [InlineData("web_enabled", "Triết học Mác là gì?", true)]
    [InlineData("web_enabled", "MSSV của em là 123456", false)]
    [InlineData("web_enabled", "Tên của em là Nguyễn Văn An", false)]
    [InlineData("web_enabled", "Giải thích slide này", false)]
    public async Task Automatic_topic_is_skipped_when_course_evidence_is_enough_or_question_is_ineligible(
        string mode, string question, bool courseEvidence)
    {
        await using var f = new Fixture(); await f.Init();
        f.Chunk.IsPublished = courseEvidence;
        await f.Db.SaveChangesAsync();
        var conversation = await f.Create();

        var result = await f.Service.AskAsync(conversation.ConversationId, new(question, mode), default);

        Assert.False(result.UsedWebSearch);
        f.Model.Verify(m => m.ExtractPublicTopicAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        f.Web.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("A topic not present in the question")]
    public async Task Ineligible_extraction_does_not_reach_web_provider(string? extractedTopic)
    {
        await using var f = new Fixture(); await f.Init();
        f.Chunk.IsPublished = false;
        await f.Db.SaveChangesAsync();
        const string question = "Triết học Mác là gì?";
        f.Model.Setup(m => m.ExtractPublicTopicAsync(question, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantPublicTopic(extractedTopic, 2, 1));
        var conversation = await f.Create();

        var result = await f.Service.AskAsync(conversation.ConversationId, new(question, "web_enabled"), default);

        Assert.False(result.UsedWebSearch);
        Assert.Equal("insufficient", result.EvidenceStatus);
        f.Web.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Follow_up_retains_topic_but_retrieves_fresh_evidence()
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create();
        f.Model.Setup(m => m.EmbedAsync("Simplify", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 0, 1 }, 5));
        await f.Service.AskAsync(c.ConversationId, new("Explain Factory Method", "course_only"), default);
        var result = await f.Service.AskAsync(c.ConversationId, new("Simplify", "course_only"), default);
        Assert.Equal("supported", result.EvidenceStatus);
        Assert.Equal(60, result.Usage.InputTokens);
        f.Model.Verify(m => m.EmbedAsync(It.Is<string>(q => q.Contains("Factory Method") && q.Contains("Simplify")), It.IsAny<CancellationToken>()), Times.Once);
        f.Model.Verify(m => m.GenerateAsync(It.Is<AssistantModelInput>(i => i.History.Count == 2 && i.Evidence.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VoiceTurnReplayIsRejectedWithoutRegeneratingOrConsumingQuota()
    {
        await using var f = new Fixture();
        await f.Init();
        var conversation = await f.Create();
        var sessionId = Guid.NewGuid();
        var request = new AskAssistantRequest("Same spoken question", "course_only")
        {
            VoiceCorrelation = new AssistantVoiceCorrelation(sessionId, Guid.NewGuid())
        };
        var first = await f.Service.AskAsync(conversation.ConversationId, request, default);
        f.Db.ChangeTracker.Clear();

        var replay = await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.AskAsync(conversation.ConversationId, request, default));
        Assert.Equal(AssistantError.Conflict, replay.Error);
        f.Model.Verify(m => m.EmbedAsync(request.Message, It.IsAny<CancellationToken>()), Times.Once);
        f.Model.Verify(m => m.GenerateAsync(It.Is<AssistantModelInput>(input => input.IsVoiceTurn), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(1, await f.Repository.CountDailyTurnsAsync(f.Student.UserId, f.Subject.UniversityId,
            DateTimeOffset.UtcNow.AddDays(-1), default));

        var second = await f.Service.AskAsync(conversation.ConversationId, request with
        {
            VoiceCorrelation = new AssistantVoiceCorrelation(sessionId, Guid.NewGuid())
        }, default);
        Assert.NotEqual(first.MessageId, second.MessageId);
        Assert.Equal(2, await f.Repository.CountDailyTurnsAsync(f.Student.UserId, f.Subject.UniversityId,
            DateTimeOffset.UtcNow.AddDays(-1), default));
    }

    [Theory]
    [InlineData(true, "interrupted")]
    [InlineData(false, "failed")]
    public async Task Cancelled_or_unavailable_voice_turn_releases_conversation_for_next_question(
        bool callerCancelled, string expectedStatus)
    {
        await using var f = new Fixture();
        await f.Init();
        var conversation = await f.Create();
        using var cancellation = new CancellationTokenSource();
        var sessionId = Guid.NewGuid();
        var turn = new AskAssistantRequest("First spoken question", "course_only")
        {
            VoiceCorrelation = new AssistantVoiceCorrelation(sessionId, Guid.NewGuid())
        };
        f.Model.Setup(m => m.EmbedAsync(turn.Message, cancellation.Token)).Returns((string _, CancellationToken ct) =>
        {
            if (callerCancelled)
            {
                cancellation.Cancel();
                return Task.FromCanceled<AssistantEmbedding>(ct);
            }

            return Task.FromException<AssistantEmbedding>(
                new LearningAssistantException(AssistantError.Unavailable, "Provider timeout."));
        });

        if (callerCancelled)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                f.Service.AskAsync(conversation.ConversationId, turn, cancellation.Token));
        }
        else
        {
            var error = await Assert.ThrowsAsync<LearningAssistantException>(() =>
                f.Service.AskAsync(conversation.ConversationId, turn, cancellation.Token));
            Assert.Equal(AssistantError.Unavailable, error.Error);
        }

        f.Db.ChangeTracker.Clear();
        var failed = await f.Db.Set<AssistantMessage>()
            .Include(m => m.Citations)
            .SingleAsync(m => m.ConversationId == conversation.ConversationId && m.Role == "assistant");
        Assert.Equal(expectedStatus, failed.Status);
        Assert.Empty(failed.Content);
        Assert.Empty(failed.Citations);
        f.Model.Verify(m => m.GenerateAsync(It.IsAny<AssistantModelInput>(), It.IsAny<CancellationToken>()), Times.Never);

        var next = await f.Service.AskAsync(conversation.ConversationId,
            new AskAssistantRequest("Next spoken question", "course_only")
            {
                VoiceCorrelation = new AssistantVoiceCorrelation(sessionId, Guid.NewGuid())
            }, default);
        Assert.NotEqual(failed.Id, next.MessageId);
        Assert.Equal("supported", next.EvidenceStatus);
    }

    [Theory]
    [InlineData(false, 2, 2, "completed")]
    [InlineData(true, 1, 0, "failed")]
    public async Task Voice_retrieval_logs_correlated_attempts_without_question_text(
        bool embeddingFails, int embeddings, int searches, string status)
    {
        await using var f = new Fixture();
        await f.Init();
        var conversation = await f.Create();
        await f.Service.AskAsync(conversation.ConversationId, new("Previous question", "course_only"), default);
        const string question = "Private follow-up question";
        var setup = f.Model.Setup(m => m.EmbedAsync(question, It.IsAny<CancellationToken>()));
        if (embeddingFails)
        {
            setup.ThrowsAsync(new InvalidOperationException("Private provider error"));
        }
        else
        {
            setup.ReturnsAsync(new AssistantEmbedding(new float[] { 0, 1 }, 5));
        }
        var correlation = new AssistantVoiceCorrelation(Guid.NewGuid(), Guid.NewGuid());
        var request = new AskAssistantRequest(question, "course_only") { VoiceCorrelation = correlation };

        if (embeddingFails)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                f.Service.AskAsync(conversation.ConversationId, request, default));
        }
        else
        {
            await f.Service.AskAsync(conversation.ConversationId, request, default);
        }

        var entry = Assert.Single(f.Logger.Invocations.Where(invocation =>
            invocation.Method.Name == nameof(ILogger.Log) &&
            invocation.Arguments[2].ToString()!.StartsWith("Assistant voice retrieval", StringComparison.Ordinal)));
        var fields = ((IReadOnlyList<KeyValuePair<string, object?>>)entry.Arguments[2]).ToDictionary();
        Assert.Equal(correlation.SessionId, fields["VoiceSessionId"]);
        Assert.Equal(correlation.TurnId, fields["VoiceTurnId"]);
        Assert.Equal(status, fields["RetrievalStatus"]);
        Assert.Equal(embeddings, fields["EmbeddingCalls"]);
        Assert.Equal(searches, fields["CourseSearchCalls"]);
        Assert.True(Assert.IsType<double>(fields["RetrievalElapsedMs"]) >= 0);
        Assert.DoesNotContain(question, entry.Arguments[2].ToString());
        Assert.DoesNotContain("Private provider error", entry.Arguments[2].ToString());
    }

    [Fact]
    public async Task New_topic_retrieves_evidence_without_embedding_the_previous_question()
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create();
        const string previous = "Triết Học Mác là gì";
        const string current = "Explain Factory Method";
        f.Model.Setup(m => m.EmbedAsync(It.Is<string>(q => q.StartsWith(previous)), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 0, 1 }, 5));

        var first = await f.Service.AskAsync(c.ConversationId, new(previous), default);
        var result = await f.Service.AskAsync(c.ConversationId, new(current), default);

        Assert.Equal("insufficient", first.EvidenceStatus);
        Assert.Equal("supported", result.EvidenceStatus);
        Assert.Equal(f.Material.MaterialId, Assert.Single(result.Sources).MaterialId);
        f.Model.Verify(m => m.EmbedAsync(current, It.IsAny<CancellationToken>()), Times.Once);
        f.Model.Verify(m => m.EmbedAsync(previous + "\n" + current, It.IsAny<CancellationToken>()), Times.Never);
        f.Web.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Forged_citation_fails_without_persisting_completed_answer()
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create();
        f.Model.Setup(m => m.GenerateAsync(It.IsAny<AssistantModelInput>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantGeneration(new[] { new AssistantPassage("course_material", "An unsupported claim", new[] { "invented" }) }, true, 5, 5));
        Assert.Equal(AssistantError.InvalidGeneration, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.AskAsync(c.ConversationId, new("Explain", "course_only"), default))).Error);
        var message = await f.Db.Set<AssistantMessage>().SingleAsync(m => m.Role == "assistant");
        Assert.Equal("failed", message.Status); Assert.Empty(message.Content); Assert.Empty(message.Citations);
    }

    [Fact]
    public async Task Demo_allows_additional_turns_after_the_daily_quota()
    {
        await using var f = new Fixture(); await f.Init();
        f.Settings.MaxDailyTurns = 1;
        f.Settings.DisableRateLimits = true;
        var conversation = await f.Create();

        await f.Service.AskAsync(conversation.ConversationId, new("First question", "course_only"), default);
        await f.Service.AskAsync(conversation.ConversationId, new("Second question", "course_only"), default);
        await f.Service.GetRealtimeContextAsync(conversation.ConversationId, default);

        Assert.Equal(4, await f.Db.Set<AssistantMessage>().CountAsync());
    }

    [Fact]
    public async Task Pending_and_daily_budget_are_enforced_before_provider()
    {
        await using var f = new Fixture(); await f.Init(); var c = await f.Create(); f.Settings.MaxDailyTurns = 1;
        await f.Service.AskAsync(c.ConversationId, new("Explain", "course_only"), default);
        Assert.Equal(AssistantError.RateLimited, (await Assert.ThrowsAsync<LearningAssistantException>(() => f.Service.AskAsync(c.ConversationId, new("Again"), default))).Error);
        f.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Context_cannot_select_material_of_another_subject()
    {
        await using var f = new Fixture(); await f.Init();
        var other = await f.Db.LearningMaterials.Include(m => m.Topic).FirstAsync(m => m.Topic.SubjectId != f.Subject.SubjectId);
        Assert.Equal(AssistantError.NotFound, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.CreateAsync(new(f.Subject.SubjectId, other.MaterialId, 1), default))).Error);
        Assert.Equal(AssistantError.Invalid, (await Assert.ThrowsAsync<LearningAssistantException>(() =>
            f.Service.CreateAsync(new(f.Subject.SubjectId, null, 1), default))).Error);
    }

    [Theory]
    [InlineData("email student@example.com")]
    [InlineData("https://internal/slide")]
    [InlineData("token abcdef")]
    [InlineData("phone 0901234567")]
    public void Public_query_rejects_obvious_sensitive_content(string query) => Assert.False(LearningAssistantService.PublicQuery(query));

    [Fact]
    public void Zero_and_mismatched_embeddings_cannot_become_evidence()
    {
        Assert.Equal(-1, CourseKnowledgeRetriever.Cosine(new float[] { 0, 0 }, new float[] { 1, 0 }));
        Assert.Equal(-1, CourseKnowledgeRetriever.Cosine(new float[] { 1 }, new float[] { 1, 0 }));
        Assert.Equal(-1, CourseKnowledgeRetriever.Cosine(new float[] { float.NaN }, new float[] { 1 }));
    }
}

