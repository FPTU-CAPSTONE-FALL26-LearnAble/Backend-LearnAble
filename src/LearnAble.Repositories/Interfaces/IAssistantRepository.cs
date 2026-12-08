using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IAssistantRepository
{
    Task<AssistantMessage?> GetMessageAsync(Guid conversationId, Guid messageId, CancellationToken ct);
    Task<bool> HasCourseAccessAsync(Guid studentId, Guid universityId, Guid subjectId, CancellationToken ct);
    Task<LearningMaterial?> GetMaterialAsync(Guid universityId, Guid subjectId, Guid materialId, CancellationToken ct);
    Task<AssistantConversation?> GetOwnedAsync(Guid studentId, Guid universityId, Guid id, CancellationToken ct);
    Task<List<AssistantConversation>> ListAsync(Guid studentId, Guid universityId, Guid subjectId, int page, int size, CancellationToken ct);
    Task<List<AssistantMessage>> HistoryAsync(Guid conversationId, int page, int size, CancellationToken ct);
    Task<List<KnowledgeChunk>> GetChunksAsync(Guid studentId, Guid universityId, Guid subjectId, Guid? materialId, string model, int limit, CancellationToken ct);
    Task<int> CountDailyTurnsAsync(Guid studentId, Guid universityId, DateTimeOffset since, CancellationToken ct);
    Task<bool> ReserveTurnAsync(Guid studentId, Guid universityId, DateTimeOffset since, int limit, CancellationToken ct);
    Task<bool> CitationsCurrentAsync(Guid universityId, Guid subjectId, IReadOnlyList<AssistantCitation> citations, CancellationToken ct);
    Task<bool> HasIndexedContextAsync(Guid universityId, Guid subjectId, Guid materialId, int? slideNumber, CancellationToken ct);
    Task RecoverInterruptedAsync(Guid conversationId, DateTimeOffset before, CancellationToken ct);
    Task<int> PurgeExpiredAsync(DateTimeOffset before, CancellationToken ct);
    Task SoftDeleteAllAsync(Guid studentId, Guid universityId, DateTimeOffset now, CancellationToken ct);
    void Add(AssistantConversation conversation);
    void Add(AssistantMessage message);
    Task SaveAsync(CancellationToken ct);
}
