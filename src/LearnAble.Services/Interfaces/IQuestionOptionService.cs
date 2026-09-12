using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionOptionService
{
    Task<PagedResult<QuestionOptionDto>> GetAllAsync(QuestionOptionQueryParameters queryParameters);
    Task<QuestionOptionDto?> GetByIdAsync(Guid id);
    Task<QuestionOptionDto> CreateAsync(CreateQuestionOptionRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateQuestionOptionRequest request);
    Task<bool> DeleteAsync(Guid id);
}
