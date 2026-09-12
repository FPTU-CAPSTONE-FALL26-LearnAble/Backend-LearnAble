using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionService
{
    Task<PagedResult<QuestionDto>> GetAllAsync(QuestionQueryParameters queryParameters);
    Task<QuestionDto?> GetByIdAsync(Guid id);
    Task<QuestionDto> CreateAsync(CreateQuestionRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateQuestionRequest request);
    Task<bool> ArchiveAsync(Guid id);
}
