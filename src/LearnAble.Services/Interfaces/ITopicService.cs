using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ITopicService
{
    Task<PagedResult<TopicDto>> GetAllAsync(TopicQueryParameters queryParameters);
    Task<TopicDto?> GetByIdAsync(Guid id);
    Task<TopicDto> CreateAsync(CreateTopicRequest request);
    Task<bool> UpdateAsync(Guid id, UpdateTopicRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
}
