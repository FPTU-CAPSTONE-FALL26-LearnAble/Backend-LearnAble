using System.Text.Json;
using System.Text.RegularExpressions;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace LearnAble.BE.Tests;

public sealed class PdfIndexLiveFactAttribute : FactAttribute
{
    public PdfIndexLiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("LEARNABLE_PDF_INDEX_LIVE_TEST") != "true")
        {
            Skip = "Opt-in paid OpenAI + S3 test with synthetic PDF and temporary S3 object.";
        }
    }
}

public sealed class LearningMaterialIndexLiveTests(ITestOutputHelper output)
{
    private sealed record Access(bool CanManage) : IMaterialAccessContext;

    [PdfIndexLiveFact]
    public async Task Real_s3_pdf_upload_is_indexed_and_real_openai_answer_has_verified_page_citation()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            var env = Path.Combine(directory.FullName, ".env");
            if (File.Exists(env)) { DotNetEnv.Env.NoClobber().Load(env); break; }
            directory = directory.Parent;
        }
        var settings = new LearningAssistantSettings
        {
            ApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "",
            Model = Environment.GetEnvironmentVariable("LearningAssistant__Model") ?? "gpt-4.1-mini",
            MaxOutputTokens = 512
        };
        Assert.False(string.IsNullOrWhiteSpace(settings.ApiKey), "No OpenAI key found; no provider request sent.");
        var materialSettings = new S3MaterialSettings
        {
            BucketName = Environment.GetEnvironmentVariable("AWS_S3_BUCKET") ?? "learnanble",
            KeyPrefix = "material/live-index-tests/" + Guid.NewGuid().ToString("N")
        };
        using var storage = new S3ObjectStorage(Options.Create(new S3StorageSettings
        {
            Region = Environment.GetEnvironmentVariable("AWS_REGION") ?? "ap-southeast-2"
        }), NullLogger<S3ObjectStorage>.Instance);
        using var handler = new ProviderHandler();
        using var http = new HttpClient(handler);
        var model = new OpenAiAssistantClient(http, Options.Create(settings), new AssistantProviderCircuit());
        // Persistence is isolated InMemory. Never connects to the configured production database.
        await using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        var repository = new LearningMaterialRepository(db);
        var indexer = new LearningMaterialIndexService(repository, storage, model, new Access(true), Options.Create(settings),
            NullLogger<LearningMaterialIndexService>.Instance);
        var materials = new LearningMaterialService(repository, storage, Options.Create(materialSettings),
            NullLogger<LearningMaterialService>.Instance, new Access(true), indexer);
        var topic = await db.Topics.FirstAsync();
        var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
        LearningMaterial? stored = null;
        var stage = "upload-and-index";
        try
        {
            var pdf = LearningMaterialServiceTests.Pdf("Two plus two equals four. This is a synthetic LearnAble PDF indexing test.");
            var uploaded = await materials.CreateAsync(new(topic.TopicId, "Synthetic PDF indexing test", null, lecturer.UserId,
                LearnAble.BE.Services.Enums.UserRole.Lecturer), "synthetic-index-test.pdf", new MemoryStream(pdf));
            stored = await db.LearningMaterials.SingleAsync(m => m.MaterialId == uploaded.MaterialId);
            Assert.True(await storage.ExistsAsync(stored.Bucket!, stored.ObjectKey!, default));
            Assert.Equal(pdf, await storage.ReadDocumentAsync(stored.Bucket!, stored.ObjectKey!, default));
            Assert.Equal(IndexingStatus.Completed, stored.IndexingStatus);
            var chunk = await db.Set<KnowledgeChunk>().SingleAsync();
            Assert.Equal(1536, chunk.Embedding.Length);
            Assert.Equal(1, chunk.PageNumber);
            output.WriteLine("LIVE_S3_UPLOAD_AND_READ=PASS; LIVE_AUTO_INDEX=PASS; pages=1; chunks=1; dimensions=1536");

            stage = "publish-and-retrieve";
            await materials.PublishAsync(stored.MaterialId);
            Assert.Equal(1, handler.EmbeddingRequests); // Publish reuses the upload's embeddings.
            var student = await db.StudentProfiles.Include(p => p.AppUser).FirstAsync(p => p.AppUser.UniversityId == stored.UniversityId);
            if (!await db.CurriculumSubjects.AnyAsync(c => c.CurriculumId == student.CurriculumId && c.SubjectId == topic.SubjectId))
            {
                db.Add(new CurriculumSubject { CurriculumId = student.CurriculumId, SubjectId = topic.SubjectId });
                await db.SaveChangesAsync();
            }
            const string question = "What is two plus two?";
            var query = await model.EmbedAsync(question, default);
            var evidence = await new CourseKnowledgeRetriever(new AssistantRepository(db), Options.Create(settings))
                .SearchAsync(student.UserId, stored.UniversityId, topic.SubjectId, query.Vector, stored.MaterialId, null, default);
            Assert.Single(evidence);
            output.WriteLine("LIVE_RETRIEVAL=PASS; score={0:F4}; page=1; publish_embedding_requests=0", evidence[0].Score);

            stage = "grounded-answer";
            var answer = await model.GenerateAsync(new AssistantModelInput(question, "en", Array.Empty<AssistantHistoryDto>(),
                evidence, stored.MaterialId, null), default);
            stage = "validate-citations";
            output.WriteLine("LIVE_GENERATION_META: passages={0}; sufficient={1}; known_source_ids={2}; passage_types={3}",
                answer.Passages.Count, answer.Sufficient, answer.SourceIds.All(id => evidence.Any(e => e.Source.Id == id)),
                string.Join(",", answer.Passages.Select(p => p.Type)));
            var verified = LearningAssistantService.ValidateGeneration(answer, evidence);
            Assert.Contains(verified, e => e.Source.MaterialId == stored.MaterialId && e.Source.PageNumber == 1);
            Assert.True(answer.Sufficient);
            output.WriteLine("LIVE_GROUNDED_ANSWER=PASS; verified_page_citations={0}; input_tokens={1}; output_tokens={2}",
                verified.Count, answer.InputTokens, answer.OutputTokens);
        }
        catch (Exception e)
        {
            // Do not include raw SDK/provider bodies, document content, credentials or signed URLs in test output.
            var reason = e is LearnAble.BE.Services.Exceptions.LearningAssistantException assistant ? assistant.Message : "assertion-or-infrastructure";
            throw new XunitException($"Live PDF test failed at {stage}; type={e.GetType().Name}; HTTP={handler.LastStatus}; provider_code={handler.LastErrorCode}; response_status={handler.ResponseStatus}; reason={reason}. No secrets logged.");
        }
        finally
        {
            // Upload may have succeeded before indexing/assertions failed. Locate only this test's unique object prefix.
            stored ??= await db.LearningMaterials.FirstOrDefaultAsync(m => m.ObjectKey != null && m.ObjectKey.StartsWith(materialSettings.KeyPrefix));
            if (stored?.ObjectKey is { } key && key.StartsWith(materialSettings.KeyPrefix + "/", StringComparison.Ordinal))
            {
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await storage.DeleteAsync(stored.Bucket!, key, cleanup.Token);
                Assert.False(await storage.ExistsAsync(stored.Bucket!, key, cleanup.Token));
                output.WriteLine("LIVE_S3_TEMP_OBJECT_CLEANUP=PASS");
            }
        }
    }

    private sealed class ProviderHandler() : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false })
    {
        public int LastStatus { get; private set; }
        public int EmbeddingRequests { get; private set; }
        public string LastErrorCode { get; private set; } = "none";
        public string ResponseStatus { get; private set; } = "none";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.AbsolutePath == "/v1/embeddings") { EmbeddingRequests++; }
            var response = await base.SendAsync(request, ct);
            LastStatus = (int)response.StatusCode;
            if (response.IsSuccessStatusCode && request.RequestUri.AbsolutePath == "/v1/responses")
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                ResponseStatus = json.RootElement.GetProperty("status").GetString() ?? "missing";
            }
            if (!response.IsSuccessStatusCode)
            {
                try
                {
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                    var code = json.RootElement.GetProperty("error").GetProperty("code").GetString();
                    if (code is not null && Regex.IsMatch(code, "^[a-z_]{1,64}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                    {
                        LastErrorCode = code;
                    }
                }
                catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { LastErrorCode = "unparseable"; }
            }
            return response;
        }
    }
}
