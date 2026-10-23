using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamAuthoringService
{
    Task<IReadOnlyList<ExamTypeDto>> GetExamTypesAsync(bool includeInactive, CancellationToken ct);
    Task<ExamTypeDto> GetExamTypeByIdAsync(Guid id, CancellationToken ct);
    Task<ExamTypeDto> SaveExamTypeAsync(Guid? id, ExamTypeRequest r, CancellationToken ct);
    Task DeleteExamTypeAsync(Guid id, CancellationToken ct);
    Task<PagedResult<ExamSubjectDto>> GetExamSubjectsAsync(ExamListQuery r, CancellationToken ct);
    Task<ExamSubjectDto> GetExamSubjectByIdAsync(Guid id, CancellationToken ct);
    Task<ExamSubjectDto> CreateExamSubjectAsync(ExamSubjectRequest r, Guid actor, CancellationToken ct);
    Task<ExamSubjectDto> UpdateExamSubjectAsync(Guid id, ExamSubjectRequest r, string? tag, Guid actor, CancellationToken ct);
    Task DeleteExamSubjectAsync(Guid id, string? tag, Guid actor, CancellationToken ct);
    Task<ExamSubjectDto> ArchiveExamSubjectAsync(Guid id, string? tag, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ExamPaperDto>> GetExamPapersAsync(Guid parent, CancellationToken ct);
    Task<ExamPaperDto> GetExamPaperByIdAsync(Guid id, CancellationToken ct);
    Task<ExamPaperDto> CreateExamPaperAsync(Guid parent, ExamPaperRequest r, Guid actor, CancellationToken ct);
    Task<ExamPaperDto> UpdateExamPaperAsync(Guid id, ExamPaperRequest r, string? tag, Guid actor, CancellationToken ct);
    Task<ExamPaperDto> PublishExamPaperAsync(Guid id, string? tag, Guid actor, CancellationToken ct);
    Task<ExamPaperDto> CreateExamPaperVersionAsync(Guid id, string? tag, Guid actor, CancellationToken ct);
    Task<ExamPaperDto> ArchiveExamPaperAsync(Guid id, string? tag, Guid actor, CancellationToken ct);
    Task DeleteExamPaperAsync(Guid id, string? tag, Guid actor, CancellationToken ct);
    Task<ExamPreview> GetExamPreviewAsync(Guid id, bool simulateShuffle, CancellationToken ct);
    Task<PagedResult<AvailableExamQuestion>> GetAvailableQuestionsAsync(Guid paperId, AvailableQuestionQuery r, CancellationToken ct);
    Task<ExamPaperDto> SetExamQuestionsAsync(Guid id, SetExamQuestionsRequest request, string? tag, Guid actor, CancellationToken ct);
    Task ActivateQuestionAsync(Guid id, CancellationToken ct);
}
