using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamTypeService
{
    Task<IReadOnlyList<ExamTypeDto>> GetExamTypesAsync(bool includeInactive, CancellationToken cancellationToken);
    Task<ExamTypeDto> GetExamTypeByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamTypeDto> SaveExamTypeAsync(Guid? id, ExamTypeRequest request, CancellationToken cancellationToken);
    Task DeleteExamTypeAsync(Guid id, CancellationToken cancellationToken);
}
