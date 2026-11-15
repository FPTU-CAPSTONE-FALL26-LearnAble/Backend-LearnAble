using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamShiftAllocationService
{
    Task<ExamShiftAllocationPlanDto> PreviewAsync(Guid shiftId, ExamShiftAllocationRequest request, CancellationToken cancellationToken);
    Task<ExamShiftAllocationAppliedDto> ApplyAsync(Guid shiftId, ExamShiftAllocationRequest request, string expectedPlanHash,
        uint revision, CancellationToken cancellationToken);
    Task<PagedResult<ExamInvigilatorCandidateDto>> GetCandidatesAsync(Guid shiftId, ExamInvigilatorQuery query, CancellationToken cancellationToken);
    Task<ExamInvigilatorImportFile> GetTemplateAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<ExamInvigilatorImportValidationDto> ValidateImportAsync(Guid shiftId, string fileName, Stream input, CancellationToken cancellationToken);
}
