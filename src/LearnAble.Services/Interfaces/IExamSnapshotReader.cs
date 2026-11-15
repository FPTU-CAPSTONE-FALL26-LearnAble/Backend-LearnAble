using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
// Internal application boundary: callers authorize attendance/grading before reading a version.
public interface IExamSnapshotReader
{
    Task<SealedPaperContent> ReadAsync(Guid versionId, CancellationToken cancellationToken);
    Task ValidateAssetsAsync(SealedPaperContent content, CancellationToken cancellationToken);
    Task<FrozenQuestion> ReadQuestionAsync(string snapshot, Guid questionId, CancellationToken cancellationToken);
    Task<string> AssetUrlAsync(ExamAsset asset, DateTimeOffset expires, CancellationToken cancellationToken);
    Task<string> AudioUrlAsync(ExamAudio audio, DateTimeOffset expires, CancellationToken cancellationToken);
}
