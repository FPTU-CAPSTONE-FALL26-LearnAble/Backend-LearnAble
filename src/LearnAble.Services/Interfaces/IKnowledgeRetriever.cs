using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IKnowledgeRetriever
{
    Task<IReadOnlyList<AssistantEvidence>> SearchAsync(Guid studentId, Guid universityId, Guid subjectId,
        float[] embedding, Guid? materialId, int? slideNumber, CancellationToken ct);
}

