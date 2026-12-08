using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class LearningMaterialRepository : GenericRepository<LearningMaterial>, ILearningMaterialRepository
{
    public Task<LearningMaterial?> GetForIndexingAsync(Guid id, CancellationToken ct) =>
        Context.LearningMaterials.Include(m => m.Topic).FirstOrDefaultAsync(m => m.MaterialId == id, ct);

    public Task<List<KnowledgeChunk>> GetIndexAsync(Guid id, CancellationToken ct) =>
        Context.Set<KnowledgeChunk>().Where(c => c.MaterialId == id).ToListAsync(ct);

    public Task<bool> IsIndexVersionCurrentAsync(Guid id, Guid revision, CancellationToken ct) =>
        Context.LearningMaterials.AsNoTracking().AnyAsync(m => m.MaterialId == id && m.Revision == revision &&
            m.Status != MaterialStatus.Archived && m.IndexingStatus == IndexingStatus.Processing, ct);

    public void ReplaceIndex(Guid id, IReadOnlyList<KnowledgeChunk> previous, IReadOnlyList<KnowledgeChunk> chunks)
    {
        if (previous.Any(c => c.MaterialId != id) || chunks.Any(c => c.MaterialId != id))
        {
            throw new ArgumentException("Index material mismatch.");
        }
        Context.RemoveRange(previous);
        Context.AddRange(chunks);
    }

    public void DiscardIndexChanges(Guid id)
    {
        foreach (var entry in Context.ChangeTracker.Entries<KnowledgeChunk>().Where(e => e.Entity.MaterialId == id).ToList())
        {
            entry.State = EntityState.Detached;
        }
        foreach (var entry in Context.ChangeTracker.Entries<MaterialSlide>().Where(e => e.Entity.MaterialId == id &&
                     e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    public Task<List<string>> GetExtractedPagesAsync(Guid materialId, string sourceHash, CancellationToken ct) =>
        Context.Set<MaterialSlide>().AsNoTracking()
            .Where(s => s.MaterialId == materialId && s.SourceHash == sourceHash)
            .OrderBy(s => s.PageNumber).Select(s => s.OriginalText).ToListAsync(ct);

    public async Task RefreshExtractedPagesAsync(LearningMaterial material, IReadOnlyList<string> pages, CancellationToken ct)
    {
        var existing = await Context.Set<MaterialSlide>().Where(s => s.MaterialId == material.MaterialId &&
            s.SourceHash == material.FileSha256).ToListAsync(ct);
        for (var i = 0; i < pages.Count; i++)
        {
            var slide = existing.SingleOrDefault(s => s.PageNumber == i + 1);
            if (slide is null)
            {
                Context.Add(new MaterialSlide { MaterialId = material.MaterialId, SourceHash = material.FileSha256!,
                    PageNumber = i + 1, OriginalText = pages[i], TtsText = pages[i],
                    ExtractionStatus = string.IsNullOrWhiteSpace(pages[i]) ? "NEEDS_MANUAL_NARRATION" : "EXTRACTED" });
            }
            else
            {
                // Backfill source evidence only; never overwrite edited narration or its audio state.
                slide.OriginalText = pages[i];
            }
        }
    }

    public async Task AddPagesAsync(LearningMaterial material, IReadOnlyList<string> pages, CancellationToken ct)
    {
        if (pages.Count == 0 || await Context.Set<MaterialSlide>().AnyAsync(s => s.MaterialId == material.MaterialId && s.SourceHash == material.FileSha256, ct))
        {
            return;
        }
        Context.Set<MaterialSlide>().AddRange(pages.Select((text, index) => new MaterialSlide
        {
            MaterialId = material.MaterialId, SourceHash = material.FileSha256!, PageNumber = index + 1,
            OriginalText = text, TtsText = text, ExtractionStatus = string.IsNullOrWhiteSpace(text) ? "NEEDS_MANUAL_NARRATION" : "EXTRACTED"
        }));
    }
    public LearningMaterialRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<Page<LearningMaterial>> GetPageAsync(LearningMaterialFilter filter, bool canManage, CancellationToken ct = default)
    {
        var query = GetQueryable().Where(material => canManage || material.Status == MaterialStatus.Published);
        // ---- Search: Title ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(lm => lm.Title.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (filter.TopicId.HasValue)
        {
            query = query.Where(lm => lm.TopicId == filter.TopicId.Value);
        }

        if (filter.UploadedBy.HasValue)
        {
            query = query.Where(lm => lm.UploadedBy == filter.UploadedBy.Value);
        }

        if (filter.MaterialType.HasValue)
        {
            query = query.Where(lm => lm.MaterialType == filter.MaterialType.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(lm => lm.Status == filter.Status.Value);
        }

        if (filter.OcrStatus.HasValue)
        {
            query = query.Where(lm => lm.OcrStatus == filter.OcrStatus.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "-UploadedAt" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "title" => isDescending ? query.OrderByDescending(lm => lm.Title) : query.OrderBy(lm => lm.Title),
            "filesizebytes" => isDescending ? query.OrderByDescending(lm => lm.FileSizeBytes) : query.OrderBy(lm => lm.FileSizeBytes),
            _ => isDescending ? query.OrderByDescending(lm => lm.UploadedAt) : query.OrderBy(lm => lm.UploadedAt)
        };
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.MaterialId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<LearningMaterial>(items, totalCount);
    }

    public Task<LearningMaterial?> GetVisibleAsync(Guid id, bool canManage, CancellationToken ct = default)
    {
        return GetQueryable().FirstOrDefaultAsync(material => material.MaterialId == id && (canManage || material.Status == MaterialStatus.Published), ct);
    }

    public Task<Guid?> GetTopicUniversityAsync(Guid topicId, CancellationToken ct)
    {
        return Context.Topics.Where(topic => topic.TopicId == topicId).Select(topic => (Guid?)topic.Subject.UniversityId).SingleOrDefaultAsync(ct);
    }

    public Task<Guid?> FindDuplicateAsync(Guid universityId, Guid exceptId, string fileHash, string? textHash, CancellationToken ct)
    {
        return GetQueryable().AsNoTracking().Where(material => material.UniversityId == universityId && material.MaterialId != exceptId && (material.FileSha256 == fileHash || (textHash != null && material.TextSha256 == textHash))).Select(material => (Guid?)material.MaterialId).FirstOrDefaultAsync(ct);
    }
}
