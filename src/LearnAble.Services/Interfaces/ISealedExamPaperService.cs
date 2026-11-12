using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;
public interface ISealedExamPaperService
{
    Task<ExamPaperDto> CreateDraftAsync(Guid paperId, Guid versionId, CancellationToken ct);
    Task<PreviewAudio> PreviewAudioAsync(Guid paperId, Guid versionId, Guid questionId, Guid? optionId, CancellationToken ct);
    Task<SealedPaperMetadata> SealAsync(Guid paperId, uint expectedRevision, CancellationToken ct);
    Task<SealedPaperMetadata> TransitionAsync(Guid paperId, Guid versionId, uint expectedRevision, bool handover, CancellationToken ct);
    Task<IReadOnlyList<SealedPaperMetadata>> ListAsync(bool pool, CancellationToken ct);
    Task<SealedPaperMetadata> GetAsync(Guid versionId, bool pool, CancellationToken ct);
    Task<SealedPaperContent> PreviewAsync(Guid paperId, Guid versionId, CancellationToken ct);
}
// Internal application boundary: callers authorize attendance/grading before reading a version.
public interface IExamSnapshotReader
{
    Task<SealedPaperContent> ReadAsync(Guid versionId, CancellationToken ct);
    Task ValidateAssetsAsync(SealedPaperContent content, CancellationToken ct);
    Task<FrozenQuestion> ReadQuestionAsync(string snapshot, Guid questionId, CancellationToken ct);
    Task<string> AudioUrlAsync(ExamAudio audio, DateTimeOffset expires, CancellationToken ct);
}
