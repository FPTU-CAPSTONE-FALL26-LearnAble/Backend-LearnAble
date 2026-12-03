using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Materials;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LearningMaterialIndexTests
{
    private sealed record Access(bool CanManage) : IMaterialAccessContext;

    private sealed class Scenario : IAsyncDisposable
    {
        public DbContextOptions<LearnAbleDbContext> DbOptions { get; } = new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        public LearnAbleDbContext Db { get; }
        public FakeMaterialStorage Storage { get; } = new();
        public Mock<IAssistantModelClient> Model { get; } = new(MockBehavior.Strict);
        public LearningAssistantSettings Settings { get; } = new() { ApiKey = "fixture-key", EmbeddingDimensions = 2 };
        public LearningMaterial Material { get; private set; } = null!;
        public LearningMaterialRepository Repository { get; }
        public LearningMaterialIndexService Indexer(bool manager = true) => new(Repository, Storage, Model.Object,
            new Access(manager), Options.Create(Settings), NullLogger<LearningMaterialIndexService>.Instance);
        public LearningMaterialService Materials(ILearningMaterialIndexService? indexer = null, IPdfPageOcr? ocr = null) => new(Repository, Storage,
            Options.Create(new S3MaterialSettings()), NullLogger<LearningMaterialService>.Instance, new Access(true), indexer ?? Indexer(), ocr);

        public Scenario()
        {
            Db = new LearnAbleDbContext(DbOptions);
            Repository = new LearningMaterialRepository(Db);
            Model.Setup(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AssistantEmbedding(new float[] { 1, 0 }, 3));
        }

        public static Task<Scenario> Create(params string[] pages) => Create(false, pages);

        public static async Task<Scenario> Create(bool automatic, params string[] pages)
        {
            var scenario = new Scenario();
            await scenario.Db.Database.EnsureCreatedAsync();
            var topic = await scenario.Db.Topics.FirstAsync();
            var lecturer = await scenario.Db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
            var bytes = Pdf(pages);
            var result = await scenario.Materials(automatic ? null : Mock.Of<ILearningMaterialIndexService>()).CreateAsync(new(topic.TopicId, "Fixture PDF", null, lecturer.UserId,
                LearnAble.BE.Services.Enums.UserRole.Lecturer), "fixture.pdf", new MemoryStream(bytes));
            scenario.Material = await scenario.Db.LearningMaterials.SingleAsync(m => m.MaterialId == result.MaterialId);
            return scenario;
        }

        public async Task PublishDirect()
        {
            Material.Status = MaterialStatus.Published;
            await Db.SaveChangesAsync();
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static byte[] Pdf(params string[] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var text in pages)
        {
            var page = builder.AddPage(595, 842);
            if (text.Length > 0) { page.AddText(text, 12, new PdfPoint(30, 750), font); }
        }
        return builder.Build();
    }

    [Fact]
    public async Task Ocr_narration_is_saved_without_ai_key_and_reused_for_indexing_without_overwriting_edits()
    {
        await using var s = await Scenario.Create("Initial text");
        var ocr = new Mock<IPdfPageOcr>();
        ocr.Setup(x => x.ReadPageAsync(It.IsAny<byte[]>(), 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync("Nội dung tiếng Việt trong ảnh");
        s.Settings.ApiKey = "";
        await s.Materials(ocr: ocr.Object).ReplaceFileAsync(s.Material.MaterialId, "scan.pdf", new MemoryStream(Pdf("")));
        var slide = await s.Db.Set<MaterialSlide>().SingleAsync(x => x.SourceHash == s.Material.FileSha256);
        Assert.Equal("Nội dung tiếng Việt trong ảnh", slide.TtsText);
        Assert.Equal(OcrStatus.Done, s.Material.OcrStatus);
        slide.TtsText = "Lecturer correction";
        await s.Db.SaveChangesAsync();
        s.Settings.ApiKey = "fixture-key";
        await s.Indexer().IndexAsync(s.Material.MaterialId);
        Assert.Equal("Nội dung tiếng Việt trong ảnh", (await s.Db.Set<KnowledgeChunk>().SingleAsync()).Content);
        Assert.Equal("Lecturer correction", slide.TtsText);
        ocr.Verify(x => x.ReadPageAsync(It.IsAny<byte[]>(), 1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Upload_and_replacement_automatically_index_drafts_without_exposing_them_to_students()
    {
        await using var s = await Scenario.Create(true, "Automatically indexed upload.");
        Assert.Equal(MaterialStatus.Draft, s.Material.Status);
        Assert.Equal(IndexingStatus.Completed, s.Material.IndexingStatus);
        Assert.Equal(OcrStatus.NotRequired, s.Material.OcrStatus);
        Assert.Single(await s.Db.Set<KnowledgeChunk>().ToListAsync());
        Assert.Null(await s.Repository.GetVisibleAsync(s.Material.MaterialId, false));
        await s.Materials().ReplaceFileAsync(s.Material.MaterialId, "replacement.pdf", new MemoryStream(Pdf("New file content.")));
        Assert.Equal(IndexingStatus.Completed, s.Material.IndexingStatus);
        var chunk = await s.Db.Set<KnowledgeChunk>().SingleAsync();
        Assert.Contains("New file content", chunk.Content);
        Assert.Equal(s.Material.Revision, chunk.DocumentVersion);
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Index_is_retrievable_only_after_publish_and_citations_keep_pdf_page_numbers()
    {
        await using var s = await Scenario.Create(true, "Grounded answer on page one.", "Evidence on page two.");
        var student = await s.Db.StudentProfiles.Include(p => p.AppUser)
            .FirstAsync(p => p.AppUser.UniversityId == s.Material.UniversityId);
        if (!await s.Db.CurriculumSubjects.AnyAsync(c => c.CurriculumId == student.CurriculumId && c.SubjectId == s.Material.Topic.SubjectId))
        {
            s.Db.Add(new CurriculumSubject { CurriculumId = student.CurriculumId, SubjectId = s.Material.Topic.SubjectId });
            await s.Db.SaveChangesAsync();
        }
        var retriever = new CourseKnowledgeRetriever(new AssistantRepository(s.Db), Options.Create(s.Settings));
        var before = await retriever.SearchAsync(student.UserId, s.Material.UniversityId, s.Material.Topic.SubjectId,
            new float[] { 1, 0 }, s.Material.MaterialId, null, default);
        Assert.Empty(before);
        await s.Materials().PublishAsync(s.Material.MaterialId);
        var after = await retriever.SearchAsync(student.UserId, s.Material.UniversityId, s.Material.Topic.SubjectId,
            new float[] { 1, 0 }, s.Material.MaterialId, null, default);
        Assert.Equal(2, after.Count);
        Assert.All(after, e =>
        {
            Assert.Equal(1, e.Score);
            Assert.Equal(s.Material.Revision, e.Source.DocumentVersion);
            Assert.Equal(s.Material.MaterialId, e.Source.MaterialId);
        });
        Assert.Equal(new int?[] { 1, 2 }, after.Select(e => e.Source.PageNumber).Order());
        await s.Materials().ArchiveAsync(s.Material.MaterialId);
        Assert.Empty(await retriever.SearchAsync(student.UserId, s.Material.UniversityId, s.Material.Topic.SubjectId,
            new float[] { 1, 0 }, s.Material.MaterialId, null, default));
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Upload_without_extractable_text_is_preserved_with_failed_index_status()
    {
        await using var s = await Scenario.Create(true, "");
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        Assert.Contains("OCR", s.Material.ProcessingError);
        Assert.True(await s.Storage.ExistsAsync(s.Material.Bucket!, s.Material.ObjectKey!, default));
    }

    [Fact]
    public async Task Publishing_pdf_indexes_each_page_and_replay_does_not_call_provider()
    {
        await using var s = await Scenario.Create("Two plus two equals four.", "The second page explains subtraction.");
        Assert.True(await s.Materials().PublishAsync(s.Material.MaterialId));
        Assert.Equal(IndexingStatus.Completed, s.Material.IndexingStatus);
        var chunks = await s.Db.Set<KnowledgeChunk>().OrderBy(c => c.PageNumber).ToListAsync();
        Assert.Equal(new int?[] { 1, 2 }, chunks.Select(c => c.PageNumber));
        Assert.All(chunks, c =>
        {
            Assert.Equal(s.Material.Revision, c.DocumentVersion);
            Assert.Equal(s.Material.UniversityId, c.UniversityId);
            Assert.Equal(s.Material.Topic.SubjectId, c.SubjectId);
            Assert.True(c.IsPublished);
            Assert.Equal(c.PageNumber, c.SlideNumber);
        });
        await s.Indexer().IndexAsync(s.Material.MaterialId);
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Legacy_published_pdf_can_be_indexed_and_metadata_changes_reuse_embeddings()
    {
        await using var s = await Scenario.Create("This is a published legacy PDF.");
        await s.PublishDirect();
        await s.Indexer().IndexAsync(s.Material.MaterialId);
        var version = s.Material.Revision;
        await s.Materials().UpdateAsync(s.Material.MaterialId, new("Updated title", "Updated description"));
        Assert.NotEqual(version, s.Material.Revision);
        Assert.Equal(IndexingStatus.Completed, s.Material.IndexingStatus);
        Assert.Equal(s.Material.Revision, (await s.Db.Set<KnowledgeChunk>().SingleAsync()).DocumentVersion);
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Publish_and_metadata_updates_succeed_when_assistant_key_is_missing()
    {
        await using var s = await Scenario.Create("PDF also used by TTS without OpenAI.");
        s.Settings.ApiKey = "";
        Assert.True(await s.Materials().PublishAsync(s.Material.MaterialId));
        Assert.Equal(MaterialStatus.Published, s.Material.Status);
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        Assert.True(await s.Materials().UpdateAsync(s.Material.MaterialId, new("Updated title", null)));
        Assert.Equal(MaterialStatus.Published, s.Material.Status);
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        Assert.NotNull(s.Material.ProcessingError);
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Scanned_pdf_fails_without_paid_calls_and_exposes_safe_ocr_guidance()
    {
        await using var s = await Scenario.Create("");
        await s.PublishDirect();
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        Assert.Contains("OCR", error.Message);
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        Assert.Empty(await s.Db.Set<KnowledgeChunk>().ToListAsync());
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Provider_failure_does_not_publish_partial_chunks_and_retry_succeeds()
    {
        await using var s = await Scenario.Create("First page.", "Second page.");
        await s.PublishDirect();
        s.Model.SetupSequence(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 1, 0 }, 1))
            .ThrowsAsync(new LearningAssistantException(AssistantError.Unavailable, "Safe provider error."))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 1, 0 }, 1))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 1, 0 }, 1));
        await Assert.ThrowsAsync<LearningAssistantException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        Assert.Empty(await s.Db.Set<KnowledgeChunk>().ToListAsync());
        await s.Indexer().IndexAsync(s.Material.MaterialId);
        Assert.Equal(IndexingStatus.Completed, s.Material.IndexingStatus);
        Assert.Equal(2, await s.Db.Set<KnowledgeChunk>().CountAsync());
    }

    [Fact]
    public async Task Archive_during_embedding_prevents_stale_index_completion()
    {
        await using var s = await Scenario.Create("Concurrent edit fixture.");
        await s.PublishDirect();
        s.Model.Setup(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(async () =>
        {
            await using var other = new LearnAbleDbContext(s.DbOptions);
            var material = await other.LearningMaterials.SingleAsync(m => m.MaterialId == s.Material.MaterialId);
            material.Status = MaterialStatus.Archived;
            material.Revision = Guid.NewGuid();
            await other.SaveChangesAsync();
            return new AssistantEmbedding(new float[] { 1, 0 }, 1);
        });
        await Assert.ThrowsAsync<MaterialConflictException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        await using var check = new LearnAbleDbContext(s.DbOptions);
        Assert.Equal(MaterialStatus.Archived, (await check.LearningMaterials.SingleAsync(m => m.MaterialId == s.Material.MaterialId)).Status);
        Assert.Empty(await check.Set<KnowledgeChunk>().ToListAsync());
    }

    [Fact]
    public async Task Unauthorized_archived_and_missing_material_never_call_provider()
    {
        await using var s = await Scenario.Create("Private draft.");
        await Assert.ThrowsAsync<ServiceUniversityAccessException>(() => s.Indexer(false).IndexAsync(s.Material.MaterialId));
        s.Material.Status = MaterialStatus.Archived;
        await s.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<MaterialConflictException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Indexer().IndexAsync(Guid.NewGuid()));
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Invalid_vectors_and_missing_api_key_mark_index_failed_without_chunks()
    {
        await using var s = await Scenario.Create("Embedding validation fixture.");
        s.Settings.ApiKey = "";
        await Assert.ThrowsAsync<LearningAssistantException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        s.Settings.ApiKey = "fixture-key";
        s.Model.Setup(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistantEmbedding(new float[] { 0, 0 }, 1));
        var error = await Assert.ThrowsAsync<LearningAssistantException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        Assert.Equal(AssistantError.InvalidGeneration, error.Error);
        Assert.Empty(await s.Db.Set<KnowledgeChunk>().ToListAsync());
    }

    [Fact]
    public async Task Other_university_cannot_index_a_material_even_with_manager_role()
    {
        await using var s = await Scenario.Create("Tenant isolation fixture.");
        var tenant = new Mock<LearnAble.BE.Repositories.Tenancy.IUniversityContext>();
        tenant.SetupGet(t => t.UniversityId).Returns(Guid.NewGuid());
        tenant.SetupGet(t => t.Role).Returns("Lecturer");
        await using var scopedDb = new LearnAbleDbContext(s.DbOptions, tenant.Object);
        var indexer = new LearningMaterialIndexService(new LearningMaterialRepository(scopedDb), s.Storage, s.Model.Object,
            new Access(true), Options.Create(s.Settings), NullLogger<LearningMaterialIndexService>.Instance);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => indexer.IndexAsync(s.Material.MaterialId));
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Cancelled_index_is_retryable_and_oversized_chunk_count_makes_no_paid_calls()
    {
        await using var s = await Scenario.Create(new string('a', 350));
        s.Settings.IndexingChunkCharacters = 200;
        s.Settings.IndexingChunkOverlap = 30;
        s.Settings.IndexingMaxChunks = 1;
        await Assert.ThrowsAsync<InvalidRequestException>(() => s.Indexer().IndexAsync(s.Material.MaterialId));
        s.Model.Verify(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        s.Settings.IndexingMaxChunks = 10;
        using var cancelled = new CancellationTokenSource();
        s.Model.Setup(m => m.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<string, CancellationToken>((_, ct) =>
        {
            cancelled.Cancel();
            return Task.FromCanceled<AssistantEmbedding>(ct);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => s.Indexer().IndexAsync(s.Material.MaterialId, cancelled.Token));
        Assert.Equal(IndexingStatus.Failed, s.Material.IndexingStatus);
        Assert.Empty(await s.Db.Set<KnowledgeChunk>().ToListAsync());
    }

    [Fact]
    public void Chunking_keeps_page_boundaries_overlap_and_rejects_over_limit_documents()
    {
        var text = new string('a', 350);
        var chunks = MaterialTextChunker.Split(new[] { text, "second page" }, 200, 30, 10);
        Assert.Equal(new[] { 1, 1, 2 }, chunks.Select(c => c.PageNumber));
        Assert.Equal(text, chunks[0].Content + chunks[1].Content[30..]);
        Assert.All(chunks, c => Assert.InRange(c.Content.Length, 1, 200));
        Assert.Throws<InvalidRequestException>(() => MaterialTextChunker.Split(new[] { text }, 200, 30, 1));
    }
}
