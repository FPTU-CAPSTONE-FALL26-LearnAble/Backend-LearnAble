using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamAuthoringService
{
    Task<PagedResult<ExamSubjectDto>> GetExamSubjectsAsync(ExamListQuery request, CancellationToken cancellationToken);
    Task<ExamSubjectDto> GetExamSubjectByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamSubjectDto> CreateExamSubjectAsync(ExamSubjectRequest request, Guid actor, CancellationToken cancellationToken);
    Task<ExamSubjectDto> UpdateCameraPolicyAsync(Guid id, ExamCameraPolicyRequest request, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<ExamSubjectDto> UpdateExamSubjectAsync(Guid id, ExamSubjectRequest request, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task DeleteExamSubjectAsync(Guid id, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<ExamSubjectDto> ArchiveExamSubjectAsync(Guid id, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExamPaperDto>> GetExamPapersAsync(Guid parent, CancellationToken cancellationToken);
    Task<ExamPaperDto> GetExamPaperByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamPaperDto> CreateExamPaperAsync(Guid parent, ExamPaperRequest request, Guid actor, CancellationToken cancellationToken);
    Task<ExamPaperDto> UpdateExamPaperAsync(Guid id, ExamPaperRequest request, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<ExamPaperDto> PublishExamPaperAsync(Guid id, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<ExamPaperDto> CreateExamPaperVersionAsync(Guid id, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<ExamPaperDto> ArchiveExamPaperAsync(Guid id, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task DeleteExamPaperAsync(Guid id, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
    Task<ExamPreview> GetExamPreviewAsync(Guid id, bool simulateShuffle, CancellationToken cancellationToken);
    Task<PagedResult<AvailableExamQuestion>> GetAvailableQuestionsAsync(Guid paperId, AvailableQuestionQuery request, CancellationToken cancellationToken);
    Task<ExamPaperDto> SetExamQuestionsAsync(Guid id, SetExamQuestionsRequest request, uint? expectedRevision, Guid actor, CancellationToken cancellationToken);
}
