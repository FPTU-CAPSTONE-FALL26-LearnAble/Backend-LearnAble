using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Questions;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamSnapshotService
{
    Task<ExamAudio> CopyAudioAsync(
        ExamAudio source,
        Guid universityId,
        Guid paperId,
        Guid questionId,
        string part,
        List<ExamAsset> staged,
        CancellationToken cancellationToken
    );
    Task<ExamImage> CopyImageAsync(ExamImage source, Guid universityId, Guid paperId, Guid questionId,
        List<ExamAsset> staged, CancellationToken cancellationToken);
    Task<FrozenQuestion> CreateAsync(
        QuestionInspection question,
        Guid universityId,
        Guid paperId,
        Guid examQuestionId,
        List<ExamAsset> staged,
        CancellationToken cancellationToken
    );
    Task CleanupAsync(IEnumerable<ExamAsset> assets);
}
