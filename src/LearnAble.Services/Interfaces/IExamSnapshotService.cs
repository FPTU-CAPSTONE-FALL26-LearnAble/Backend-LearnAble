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
        List<ExamAudio> staged,
        CancellationToken cancellationToken
    );
    Task<FrozenQuestion> CreateAsync(
        QuestionInspection question,
        Guid universityId,
        Guid paperId,
        Guid examQuestionId,
        List<ExamAudio> staged,
        CancellationToken cancellationToken
    );
    Task CleanupAsync(IEnumerable<ExamAudio> assets);
}
