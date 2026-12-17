using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class AssistantRepository(LearnAbleDbContext db) : IAssistantRepository
{
    public Task<AssistantMessage?> GetMessageAsync(Guid conversationId, Guid messageId, CancellationToken ct) =>
        db.Set<AssistantMessage>().AsNoTracking().Include(m => m.Citations)
            .FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.Id == messageId, ct);

    public Task<bool> HasCourseAccessAsync(Guid studentId, Guid universityId, Guid subjectId, CancellationToken ct) =>
        db.StudentProfiles.AnyAsync(s => s.UserId == studentId && s.AppUser.UniversityId == universityId &&
            s.AppUser.Role == UserRole.Student && s.AppUser.Status == UserStatus.Active && s.EnrollmentStatus == EnrollmentStatus.Studying &&
            db.CurriculumSubjects.Any(c => c.CurriculumId == s.CurriculumId && c.SubjectId == subjectId &&
                c.Subject.UniversityId == universityId && c.Subject.IsActive), ct);

    public Task<LearningMaterial?> GetMaterialAsync(Guid universityId, Guid subjectId, Guid materialId, CancellationToken ct) =>
        db.LearningMaterials.AsNoTracking().FirstOrDefaultAsync(m => m.MaterialId == materialId && m.UniversityId == universityId &&
            m.Topic.SubjectId == subjectId && m.Topic.IsActive && m.Status == MaterialStatus.Published, ct);

    public Task<AssistantConversation?> GetOwnedAsync(Guid studentId, Guid universityId, Guid id, CancellationToken ct) =>
        db.Set<AssistantConversation>().FirstOrDefaultAsync(c => c.Id == id && c.StudentId == studentId && c.UniversityId == universityId && c.DeletedAt == null, ct);

    public Task<List<AssistantConversation>> ListAsync(Guid studentId, Guid universityId, Guid subjectId, int page, int size, CancellationToken ct) =>
        db.Set<AssistantConversation>().AsNoTracking().Where(c => c.StudentId == studentId && c.UniversityId == universityId &&
            c.SubjectId == subjectId && c.DeletedAt == null).OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);

    public Task<List<AssistantMessage>> HistoryAsync(Guid conversationId, int page, int size, CancellationToken ct) =>
        db.Set<AssistantMessage>().AsNoTracking().Include(m => m.Citations).Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);

    public Task<List<KnowledgeChunk>> GetChunksAsync(Guid studentId, Guid universityId, Guid subjectId, Guid? materialId, string model, int limit, CancellationToken ct) =>
        db.Set<KnowledgeChunk>().AsNoTracking().Include(c => c.Material).Where(c => c.UniversityId == universityId && c.SubjectId == subjectId &&
            c.Material.UniversityId == universityId && c.Material.Topic.SubjectId == subjectId && c.Material.Topic.IsActive &&
            c.IsPublished && c.Material.Status == MaterialStatus.Published && c.Material.IndexingStatus == IndexingStatus.Completed && c.DocumentVersion == c.Material.Revision &&
            c.EmbeddingModel == model && (!materialId.HasValue || c.MaterialId == materialId) &&
            db.StudentProfiles.Any(s => s.UserId == studentId && s.AppUser.UniversityId == universityId &&
                s.AppUser.Role == UserRole.Student && s.AppUser.Status == UserStatus.Active && s.EnrollmentStatus == EnrollmentStatus.Studying &&
                db.CurriculumSubjects.Any(cs => cs.CurriculumId == s.CurriculumId && cs.SubjectId == c.SubjectId && cs.Subject.IsActive)))
            .OrderBy(c => c.Id).Take(limit + 1).ToListAsync(ct);

    public Task<int> CountDailyTurnsAsync(Guid studentId, Guid universityId, DateTimeOffset since, CancellationToken ct) =>
        db.Set<AssistantMessage>().CountAsync(m => m.Role == "user" && m.CreatedAt >= since &&
            m.Conversation.StudentId == studentId && m.Conversation.UniversityId == universityId, ct);

    public async Task<bool> ReserveTurnAsync(Guid studentId, Guid universityId, DateTimeOffset since, int limit, CancellationToken ct)
    {
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        if (transaction is not null)
        {
            // Serialize quota reservations across conversations and API replicas for this student.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE user_id={studentId} AND university_id={universityId} FOR UPDATE", ct);
        }
        if (await CountDailyTurnsAsync(studentId, universityId, since, ct) >= limit) return false;
        await SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<bool> CitationsCurrentAsync(Guid universityId, Guid subjectId, IReadOnlyList<AssistantCitation> citations, CancellationToken ct)
    {
        foreach (var citation in citations.Where(c => c.MaterialId.HasValue))
        {
            if (!await db.Set<KnowledgeChunk>().AnyAsync(c => c.Id == citation.ChunkId && c.MaterialId == citation.MaterialId &&
                c.UniversityId == universityId && c.SubjectId == subjectId && c.Material.UniversityId == universityId &&
                c.Material.Topic.SubjectId == subjectId && c.Material.Topic.IsActive && c.IsPublished &&
                c.Material.Status == MaterialStatus.Published && c.DocumentVersion == citation.DocumentVersion && c.Material.Revision == citation.DocumentVersion, ct))
            {
                return false;
            }
        }
        return true;
    }

    public void Add(AssistantConversation conversation) => db.Add(conversation);
    public Task<bool> HasIndexedContextAsync(Guid universityId, Guid subjectId, Guid materialId, int? slideNumber, CancellationToken ct) =>
        db.Set<KnowledgeChunk>().AnyAsync(c => c.UniversityId == universityId && c.SubjectId == subjectId && c.MaterialId == materialId &&
            c.Material.UniversityId == universityId && c.Material.Topic.SubjectId == subjectId && c.Material.Status == MaterialStatus.Published &&
            c.IsPublished && c.DocumentVersion == c.Material.Revision && (!slideNumber.HasValue || c.SlideNumber == slideNumber), ct);

    public async Task RecoverInterruptedAsync(Guid conversationId, DateTimeOffset before, CancellationToken ct)
    {
        var pending = await db.Set<AssistantMessage>().Where(m => m.ConversationId == conversationId && m.Status == "pending" && m.CreatedAt < before).ToListAsync(ct);
        foreach (var message in pending) message.Status = "interrupted";
        if (pending.Count > 0) await SaveAsync(ct);
    }

    public void Add(AssistantMessage message) => db.Add(message);
    public async Task SoftDeleteAllAsync(Guid studentId, Guid universityId, DateTimeOffset now, CancellationToken ct)
    {
        var conversations = db.Set<AssistantConversation>()
            .Where(c => c.StudentId == studentId && c.UniversityId == universityId && c.DeletedAt == null);
        var revision = Guid.NewGuid();
        if (db.Database.IsRelational())
        {
            await conversations.ExecuteUpdateAsync(setters => setters
                .SetProperty(c => c.DeletedAt, (DateTimeOffset?)now)
                .SetProperty(c => c.UpdatedAt, now)
                .SetProperty(c => c.Revision, revision), ct);
            return;
        }
        foreach (var conversation in await conversations.ToListAsync(ct))
        {
            conversation.DeletedAt = now;
            conversation.UpdatedAt = now;
            conversation.Revision = revision;
        }
        await SaveAsync(ct);
    }

    public Task<int> PurgeExpiredAsync(DateTimeOffset before, CancellationToken ct)
    {
        // Deliberate cross-tenant background maintenance. HTTP routes never call this operation.
        // Cascading foreign keys remove messages, citations and tool records atomically.
        var expired = db.Set<AssistantConversation>().IgnoreQueryFilters()
            .Where(c => c.CreatedAt < before || c.DeletedAt < before).OrderBy(c => c.Id).Take(100);
        return expired.ExecuteDeleteAsync(ct);
    }

    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new RepositoryException(PersistenceFailure.Concurrency, "Assistant conversation changed. Retry."); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_assistant_message" })
        {
            throw new RepositoryException(PersistenceFailure.Concurrency, "Assistant message already exists.");
        }
        catch (DbUpdateException) { throw new RepositoryException(PersistenceFailure.Storage); }
    }
}
