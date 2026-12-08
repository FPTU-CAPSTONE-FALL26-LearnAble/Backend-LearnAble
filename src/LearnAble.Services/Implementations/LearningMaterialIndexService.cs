using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Materials;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class LearningMaterialIndexService(ILearningMaterialRepository repository, IMaterialObjectStorage storage,
    IAssistantModelClient model, IMaterialAccessContext access, IOptions<LearningAssistantSettings> options,
    ILogger<LearningMaterialIndexService> logger, IImageOcr? imageOcr = null) : ILearningMaterialIndexService
{
    public async Task IndexAsync(Guid materialId, CancellationToken ct = default)
    {
        if (!access.CanManage)
        {
            throw new ServiceUniversityAccessException("Only lecturers can index learning materials.");
        }
        // Query filters enforce the caller's university; never accept a university or subject ID from the request.
        var material = await repository.GetForIndexingAsync(materialId, ct)
            ?? throw new EntityNotFoundException("Learning material", materialId);
        if (material.MaterialType is not (MaterialType.PDF or MaterialType.PPTX) || material.Bucket is null || material.ObjectKey is null)
        {
            throw new InvalidRequestException("Indexing requires a managed PDF or PPTX file. Upload the document first.");
        }
        if (material.Status == MaterialStatus.Archived || !material.Topic.IsActive)
        {
            throw new MaterialConflictException("Indexing requires a draft or published document in an active topic.");
        }
        var settings = options.Value;
        if (material.IndexingStatus == IndexingStatus.Processing && material.UpdatedAt > DateTimeOffset.UtcNow.AddMinutes(-10))
        {
            throw new MaterialConflictException("This document is already being indexed. Retry later.");
        }
        var previous = await repository.GetIndexAsync(materialId, ct);
        if (material.IndexingStatus == IndexingStatus.Completed && previous.Count > 0 &&
            (material.MaterialType != MaterialType.PPTX || imageOcr is null || material.OcrStatus == OcrStatus.Done) &&
            previous.All(c => c.DocumentVersion == material.Revision && c.EmbeddingModel == settings.EmbeddingModel &&
                c.IsPublished && ValidVector(c.Embedding, settings.EmbeddingDimensions)))
        {
            return;
        }
        // Optimistic claim. A replacement, archive, metadata edit or second claim changes Revision and prevents stale completion.
        material.Revision = Guid.NewGuid();
        material.IndexingStatus = IndexingStatus.Processing;
        material.ProcessingError = null;
        material.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            await repository.SaveChangesAsync(ct);
        }
        catch (RepositoryException e) when (e.Failure == PersistenceFailure.Concurrency)
        {
            repository.Detach(material);
            throw new MaterialConflictException("Document changed before indexing started. Reload and retry.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.IndexingTimeoutSeconds));
        try
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                throw new LearningAssistantException(AssistantError.Unavailable, "Configure the assistant API key before indexing documents.");
            }
            var bytes = await storage.ReadDocumentAsync(material.Bucket, material.ObjectKey, timeout.Token);
            using var stream = new MemoryStream(bytes, false);
            var document = await DocumentUpload.ReadAsync(material.FileName, stream, timeout.Token,
                imageOcr: material.OcrStatus == OcrStatus.Done ? null : imageOcr);
            if (material.FileSha256 is not null && material.FileSha256 != document.FileHash)
            {
                throw new InvalidRequestException("Stored document differs from the uploaded version. Replace the file and retry.");
            }
            // Reuse extraction from upload, never lecturer narration or a second OCR run.
            var pages = document.Pages;
            if (material.OcrStatus == OcrStatus.Done && material.FileSha256 is not null)
            {
                var extracted = await repository.GetExtractedPagesAsync(materialId, material.FileSha256, timeout.Token);
                if (extracted.Count != document.PageCount)
                {
                    throw new InvalidRequestException("Extracted document pages/slides are incomplete. Re-upload the document to retry OCR.");
                }
                pages = extracted;
            }
            var texts = MaterialTextChunker.Split(pages, settings.IndexingChunkCharacters,
                settings.IndexingChunkOverlap, settings.IndexingMaxChunks);
            if (texts.Count == 0)
            {
                throw new InvalidRequestException(material.MaterialType == MaterialType.PPTX
                    ? "PPTX has no readable slide text after extraction/OCR. Add text or use clearer embedded images."
                    : "PDF has no extractable text. OCR is required for scanned PDFs; upload a searchable PDF.");
            }
            if (material.MaterialType == MaterialType.PDF && material.OcrStatus != OcrStatus.Done)
            { material.OcrStatus = pages.Any(string.IsNullOrWhiteSpace) ? OcrStatus.Pending : OcrStatus.NotRequired; }
            var cache = previous.Where(c => c.EmbeddingModel == settings.EmbeddingModel && ValidVector(c.Embedding, settings.EmbeddingDimensions))
                .GroupBy(c => c.Content, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Embedding, StringComparer.Ordinal);
            var chunks = new List<KnowledgeChunk>();
            foreach (var text in texts)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (!cache.TryGetValue(text.Content, out var vector))
                {
                    vector = (await model.EmbedAsync(text.Content, timeout.Token)).Vector;
                    if (!ValidVector(vector, settings.EmbeddingDimensions))
                    {
                        throw new LearningAssistantException(AssistantError.InvalidGeneration, "Provider returned an invalid document embedding.");
                    }
                    cache[text.Content] = vector;
                }
                chunks.Add(new KnowledgeChunk
                {
                    UniversityId = material.UniversityId, SubjectId = material.Topic.SubjectId, MaterialId = materialId,
                    DocumentVersion = material.Revision, Content = text.Content, PageNumber = text.PageNumber,
                    SlideNumber = text.PageNumber, EmbeddingModel = settings.EmbeddingModel, Embedding = vector, IsPublished = true
                });
            }
            if (!await repository.IsIndexVersionCurrentAsync(materialId, material.Revision, timeout.Token))
            {
                throw new MaterialConflictException("Document changed during indexing. Reload and retry the current version.");
            }
            repository.ReplaceIndex(materialId, previous, chunks);
            if (document.UsedOcr && material.MaterialType == MaterialType.PPTX)
            {
                await repository.RefreshExtractedPagesAsync(material, pages, timeout.Token);
                material.OcrStatus = OcrStatus.Done;
            }
            else { await repository.AddPagesAsync(material, pages, timeout.Token); }
            material.PageCount = document.PageCount;
            material.IndexingStatus = IndexingStatus.Completed;
            material.ProcessingError = pages.Any(string.IsNullOrWhiteSpace)
                ? material.MaterialType == MaterialType.PPTX
                    ? "Some PPTX slides have no readable text after extraction/OCR and were not indexed."
                    : "Some PDF pages have no extractable text and were not indexed; OCR may be required."
                : null;
            material.UpdatedAt = DateTimeOffset.UtcNow;
            // Single SaveChanges atomically replaces chunks and completes the material status.
            await repository.SaveChangesAsync(timeout.Token);
            logger.LogInformation("Indexed document {MaterialId}: {PageCount} pages, {ChunkCount} chunks.", materialId, document.PageCount, chunks.Count);
        }
        catch (MaterialConflictException)
        {
            repository.DiscardIndexChanges(materialId);
            repository.Detach(material);
            throw;
        }
        catch (RepositoryException e) when (e.Failure == PersistenceFailure.Concurrency)
        {
            repository.DiscardIndexChanges(materialId);
            repository.Detach(material);
            throw new MaterialConflictException("Document changed during indexing. Reload and retry the current version.");
        }
        catch (Exception e) when (e is not OutOfMemoryException and not StackOverflowException)
        {
            repository.DiscardIndexChanges(materialId);
            material.IndexingStatus = IndexingStatus.Failed;
            material.ProcessingError = e is InvalidRequestException ? e.Message : "Document indexing failed. Check provider/storage configuration and retry indexing.";
            material.UpdatedAt = DateTimeOffset.UtcNow;
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await repository.SaveChangesAsync(cleanup.Token); }
            catch (RepositoryException failure) when (failure.Failure == PersistenceFailure.Concurrency)
            {
                repository.Detach(material);
                throw new MaterialConflictException("Document changed during indexing. Reload and retry the current version.");
            }
            logger.LogWarning("Document indexing failed for {MaterialId} ({ErrorType}).", materialId, e.GetType().Name);
            if (e is OperationCanceledException && !ct.IsCancellationRequested)
            {
                throw new LearningAssistantException(AssistantError.Unavailable, "Document indexing timed out. Retry or split the document into smaller files.");
            }
            throw;
        }
    }

    private static bool ValidVector(float[] vector, int dimensions) => vector.Length == dimensions &&
        vector.All(float.IsFinite) && vector.Any(v => v != 0);
}
