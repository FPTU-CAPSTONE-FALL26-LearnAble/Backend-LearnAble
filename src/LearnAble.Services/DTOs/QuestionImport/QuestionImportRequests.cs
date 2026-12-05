namespace LearnAble.BE.Services.DTOs;

public sealed record QuestionImportRequest(Guid SubjectId, Guid ActorId, string ExpectedFileSha256,
    bool AcknowledgeWarnings, string? ExpectedWarningFingerprint, Guid? ExamPaperId = null, uint? ExpectedPaperRevision = null);
