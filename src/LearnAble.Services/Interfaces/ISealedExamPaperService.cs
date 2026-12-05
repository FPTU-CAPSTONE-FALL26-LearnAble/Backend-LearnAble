using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface ISealedExamPaperService
{
    Task<PreviewAudio> PreviewScenarioAudioAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken);
    Task<ExamPaperDto> CreateDraftAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken);
    Task<ExamImageView> PreviewImageAsync(Guid paperId, Guid versionId, Guid questionId, Guid imageId, CancellationToken cancellationToken);
    Task<PreviewAudio> PreviewAudioAsync(
        Guid paperId,
        Guid versionId,
        Guid questionId,
        Guid? optionId,
        CancellationToken cancellationToken
    );
    Task<SealedPaperMetadata> SealAsync(Guid paperId, uint expectedRevision, CancellationToken cancellationToken);
    Task<SealedPaperMetadata> TransitionAsync(
        Guid paperId,
        Guid versionId,
        uint expectedRevision,
        bool handover,
        CancellationToken cancellationToken
    );
    Task<IReadOnlyList<SealedPaperMetadata>> ListAsync(bool pool, CancellationToken cancellationToken);
    Task<SealedPaperMetadata> GetOwnedVersionAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken);
    Task<SealedPaperMetadata> GetAsync(Guid versionId, bool pool, CancellationToken cancellationToken);
    Task<SealedPaperContent> PreviewAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken);
}
